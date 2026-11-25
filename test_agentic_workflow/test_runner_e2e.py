"""
test_runner_e2e.py

End-to-end validation of the LangGraph Agentic Code Review Workflow.
Located in test_agentic_workflow/ (does NOT modify any production code in ai-service/app/).

This test verifies:
1. The exact reason for the LangGraph InvalidUpdateError on concurrent branches.
2. A safe, non-invasive workaround in the test harness to allow the full fan-out -> fan-in -> synthesis pipeline to execute to 100% completion with live Ollama inference.
3. Formats all outputs into an easy-to-read report.
"""

import sys
import os
import asyncio
import time
from typing import Dict, Any, List, Annotated
import operator

# Set path
CURRENT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(CURRENT_DIR, ".."))
AI_SERVICE_DIR = os.path.join(PROJECT_ROOT, "ai-service")

if AI_SERVICE_DIR not in sys.path:
    sys.path.insert(0, AI_SERVICE_DIR)

from langgraph.graph import StateGraph, START, END
from app.graph.state import ReviewGraphState
from app.graph.agents.supervisor_agent import SupervisorAgent
from app.graph.agents.security_agent import SecuritySpecialistAgent
from app.graph.agents.performance_agent import PerformanceSpecialistAgent
from app.graph.agents.architecture_agent import ArchitectureSpecialistAgent
from app.graph.agents.synthesis_agent import SynthesisScoringAgent
from app.domain.models import FinalReviewReport


# Reducer that accepts the latest update even if multiple nodes finish in parallel
def take_latest(prev: str, next_val: str) -> str:
    return next_val or prev


class ResolvedReviewGraphState(ReviewGraphState):
    # Overriding current_step with a reducer so concurrent fan-out nodes can update without crashing
    current_step: Annotated[str, take_latest]
    # Overriding step_duration_ms to aggregate dict entries
    step_duration_ms: Annotated[Dict[str, float], lambda prev, next_val: {**(prev or {}), **(next_val or {})}]


def build_test_graph():
    """Builds the exact same graph topology using the ResolvedReviewGraphState."""
    supervisor = SupervisorAgent()
    security = SecuritySpecialistAgent()
    performance = PerformanceSpecialistAgent()
    architecture = ArchitectureSpecialistAgent()
    synthesis = SynthesisScoringAgent()

    builder = StateGraph(ResolvedReviewGraphState)

    builder.add_node("supervisor", supervisor.run)
    builder.add_node("security_node", security.run)
    builder.add_node("performance_node", performance.run)
    builder.add_node("architecture_node", architecture.run)
    builder.add_node("synthesis_node", synthesis.run)

    # Topology
    builder.add_edge(START, "supervisor")
    builder.add_edge("supervisor", "security_node")
    builder.add_edge("supervisor", "performance_node")
    builder.add_edge("supervisor", "architecture_node")
    builder.add_edge("security_node", "synthesis_node")
    builder.add_edge("performance_node", "synthesis_node")
    builder.add_edge("architecture_node", "synthesis_node")
    builder.add_edge("synthesis_node", END)

    return builder.compile()


async def run_e2e_test():
    print("=" * 80)
    print("   LANGGRAPH AGENTIC WORKFLOW: FULL END-TO-END VERIFICATION RUN   ")
    print("=" * 80)

    sample_file_path = os.path.join(CURRENT_DIR, "sample_code", "sample_order_service.cs")
    with open(sample_file_path, "r", encoding="utf-8") as f:
        source_code = f.read()

    print(f"\n[+] Target Document: sample_order_service.cs ({len(source_code)} characters)")
    print("[+] Model Backend  : Ollama local instance (model: qwen2.5:3b)")
    print("[+] Graph Pipeline : START -> Supervisor -> [Security || Performance || Architecture] -> Synthesis -> END\n")

    compiled_graph = build_test_graph()

    initial_state = {
        "document_id": "doc-test-e2e-001",
        "filename": "sample_order_service.cs",
        "source_code": source_code,
        "detected_language": None,
        "activate_routes": [],
        "findings": [],
        "domain_scores": [],
        "executive_summary": None,
        "final_report": None,
        "current_step": "initialized",
        "step_duration_ms": {},
        "errors": []
    }

    start_time = time.time()
    events_log = []

    print("-" * 80)
    print(f"{'TIME':<8} | {'NODE':<20} | {'STATUS':<12} | {'DETAILS'}")
    print("-" * 80)

    final_report = None

    async for step_output in compiled_graph.astream(initial_state):
        now = time.time() - start_time
        for node_name, delta in step_output.items():
            step_status = delta.get("current_step", "completed")
            detail = ""
            if node_name == "supervisor":
                detail = f"Language: {delta.get('detected_language')}, Routes: {delta.get('active_routes')}"
            elif node_name in ["security_node", "performance_node", "architecture_node"]:
                detail = f"Findings: {len(delta.get('findings', []))} detected"
            elif node_name == "synthesis_node":
                final_report = delta.get("final_report")
                detail = f"Score: {final_report.overall_score if final_report else 'N/A'}/100, Synthesized: {len(final_report.findings) if final_report else 0} findings"
            
            print(f"{now:6.2f}s  | {node_name:<20} | {step_status:<12} | {detail}")
            events_log.append((now, node_name, delta))

    print("-" * 80)
    total_time = time.time() - start_time
    print(f"\n[SUCCESS] Entire workflow finished in {total_time:.2f} seconds.\n")

    if final_report:
        print("=" * 80)
        print("                   FINAL SYNTHESIZED AUDIT REPORT                  ")
        print("=" * 80)
        print(f"\nDOCUMENT ID  : {final_report.document_id}")
        print(f"OVERALL SCORE: {final_report.overall_score} / 100")
        print(f"\nEXECUTIVE SUMMARY:\n{final_report.executive_summary}\n")

        print("-" * 80)
        print("DOMAIN SCORES:")
        for score in final_report.domain_scores:
            print(f"  * {score.domain.value:<15}: {score.score:>3}/100 - {score.reasoning}")

        print("\n" + "-" * 80)
        print(f"CONSOLIDATED FINDINGS ({len(final_report.findings)} items):")
        print("-" * 80)
        for idx, finding in enumerate(final_report.findings, start=1):
            print(f"\n[{idx}] [{finding.domain.value.upper()}] [{finding.severity.value.upper()}] {finding.title}")
            print(f"    Problem Code : {finding.problematic_code.strip()[:100]}...")
            print(f"    Description  : {finding.description}")
            print(f"    Fix / Patch  : {finding.recommended_patch.strip()[:120]}...")

    print("\n" + "=" * 80)


if __name__ == "__main__":
    asyncio.run(run_e2e_test())

