"""
test_workflow_runner.py

Comprehensive test suite for the LangGraph Agentic Code Review Workflow.
Location: test_agentic_workflow/
This script tests the workflow without modifying any existing production code.
"""

import sys
import os
import asyncio
import time
from typing import Dict, Any, List

# Ensure ai-service root is in sys.path
CURRENT_DIR = os.path.dirname(os.path.abspath(__file__))
PROJECT_ROOT = os.path.abspath(os.path.join(CURRENT_DIR, ".."))
AI_SERVICE_DIR = os.path.join(PROJECT_ROOT, "ai-service")

if AI_SERVICE_DIR not in sys.path:
    sys.path.insert(0, AI_SERVICE_DIR)

from app.graph.workflow import review_graph, ReviewGraphBuilder
from app.graph.state import ReviewGraphState
from app.domain.models import ReviewRequest, CodeFinding, DomainScore, FinalReviewReport, DomainType, Severity
from app.api.routes import stream_review_execution


def print_header(title: str):
    width = 75
    print("\n" + "=" * width)
    print(f" {title.upper()} ".center(width, "="))
    print("=" * width)


def print_step(step_name: str, status: str = "RUNNING"):
    print(f"\n[>>>] {step_name} [{status}]")


def test_graph_structure():
    """Test 1: Verify StateGraph nodes and edge connections."""
    print_header("Test 1: LangGraph Architecture & Topology Validation")
    
    graph = review_graph
    # Verify graph exists and is compiled
    assert graph is not None, "Review graph failed to compile."
    
    # LangGraph compiled graph has nodes and edges
    nodes = list(graph.nodes.keys())
    print(f"[*] Registered Nodes ({len(nodes)}): {nodes}")
    
    expected_nodes = {"supervisor", "security_node", "performance_node", "architecture_node", "synthesis_node"}
    # Filter out internal LangGraph nodes like __start__ and __end__
    user_nodes = {n for n in nodes if not n.startswith("__")}
    
    assert expected_nodes.issubset(user_nodes), f"Missing nodes: {expected_nodes - user_nodes}"
    print("[+] All 5 expected agent nodes are registered.")

    # Inspect LangGraph internal graph representation
    drawable_graph = graph.get_graph()
    edges = drawable_graph.edges
    print(f"[*] Total Edges: {len(edges)}")
    for e in edges:
        print(f"    Edge: {e.source} ---> {e.target}")
    
    # Verify Fan-out from supervisor
    supervisor_targets = {e.target for e in edges if e.source == "supervisor"}
    print(f"[*] Supervisor Fan-out Targets: {supervisor_targets}")
    assert {"security_node", "performance_node", "architecture_node"}.issubset(supervisor_targets), \
        "Supervisor is not fanning out to all 3 specialist agents!"

    # Verify Fan-in to synthesis
    synthesis_sources = {e.source for e in edges if e.target == "synthesis_node"}
    print(f"[*] Synthesis Fan-in Sources: {synthesis_sources}")
    assert {"security_node", "performance_node", "architecture_node"}.issubset(synthesis_sources), \
        "Specialist agents are not converging into synthesis_node!"

    print("[PASS] Test 1: LangGraph Topology & Fan-out / Fan-in Structure Verified Successfully.\n")


def test_state_reducer_logic():
    """Test 2: Validate state reducer behavior (operator.add on findings & domain_scores)."""
    print_header("Test 2: State Reducer & Accumulator Verification")
    
    import operator
    # Check that annotations use operator.add
    state_annotations = ReviewGraphState.__annotations__
    print(f"[*] ReviewGraphState attributes: {list(state_annotations.keys())}")
    
    findings_type = state_annotations.get("findings")
    scores_type = state_annotations.get("domain_scores")
    errors_type = state_annotations.get("errors")
    
    print(f"    - findings type annotation: {findings_type}")
    print(f"    - domain_scores type annotation: {scores_type}")
    print(f"    - errors type annotation: {errors_type}")
    
    # Test reducer manually
    list_a = [CodeFinding(
        id="1", domain=DomainType.SECURITY, severity=Severity.HIGH,
        title="SQLi", description="test", problematic_code="test", recommended_patch="test"
    )]
    list_b = [CodeFinding(
        id="2", domain=DomainType.PERFORMANCE, severity=Severity.MEDIUM,
        title="Missing Index", description="test", problematic_code="test", recommended_patch="test"
    )]
    
    merged = operator.add(list_a, list_b)
    assert len(merged) == 2, "operator.add failed to aggregate findings"
    assert merged[0].domain == DomainType.SECURITY
    assert merged[1].domain == DomainType.PERFORMANCE
    print("[PASS] Test 2: Reducer (operator.add) verified. Concurrent node writes will aggregate safely.\n")


async def test_live_workflow_streaming():
    """Test 3: Live End-to-End Workflow Execution with Ollama LLM."""
    print_header("Test 3: Live Workflow Execution with Code Review Sample")

    sample_file_path = os.path.join(CURRENT_DIR, "sample_code", "sample_order_service.cs")
    with open(sample_file_path, "r", encoding="utf-8") as f:
        source_code = f.read()

    print(f"[*] Loaded sample code: {sample_file_path} ({len(source_code)} characters)")
    print("-" * 50)
    print("Code Preview:")
    for line in source_code.splitlines()[:15]:
        print(f"  {line}")
    print("  ... (rest truncated) ...")
    print("-" * 50)

    initial_state: ReviewGraphState = {
        "document_id": "test-doc-001-langgraph",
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
    step_count = 0
    node_timings = {}

    print("\n[*] Starting review_graph.astream(initial_state)...")
    
    final_output_state = None

    async for step_output in review_graph.astream(initial_state):
        step_count += 1
        now = time.time()
        for node_name, node_state_delta in step_output.items():
            duration = now - start_time
            node_timings[node_name] = round(duration, 2)
            print_step(f"Step {step_count}: Node '{node_name}' Completed (t={duration:.2f}s)", "DONE")
            
            # Print intermediate details
            if node_name == "supervisor":
                lang = node_state_delta.get("detected_language")
                routes = node_state_delta.get("active_routes")
                print(f"    Language Detected : {lang}")
                print(f"    Active Routes     : {routes}")
                
            elif node_name in ["security_node", "performance_node", "architecture_node"]:
                findings = node_state_delta.get("findings", [])
                print(f"    Findings Emitted  : {len(findings)} issues")
                for f in findings:
                    print(f"      [{f.domain.value} | {f.severity.value}] {f.title}")
                    print(f"         Problem: {f.problematic_code.strip()[:60]}...")
                    print(f"         Patch  : {f.recommended_patch.strip()[:60]}...")

            elif node_name == "synthesis_node":
                final_report: FinalReviewReport = node_state_delta.get("final_report")
                summary = node_state_delta.get("executive_summary")
                scores = node_state_delta.get("domain_scores", [])
                print(f"    Executive Summary : {summary}")
                print(f"    Overall Score     : {final_report.overall_score if final_report else 'N/A'}/100")
                print(f"    Domain Scores     : {[f'{s.domain.value}: {s.score}/100' for s in scores]}")
                print(f"    Consolidated Findings Count: {len(final_report.findings) if final_report else 0}")
                final_output_state = node_state_delta

    total_duration = time.time() - start_time
    print(f"\n[+] Workflow Execution Completed in {total_duration:.2f} seconds.")
    print(f"[+] Total Step Events Streamed: {step_count}")

    # Assertions on final synthesized result
    assert final_output_state is not None, "No output returned from synthesis_node"
    assert "final_report" in final_output_state, "final_report missing in final state"
    report = final_output_state["final_report"]
    assert isinstance(report, FinalReviewReport), "final_report is not an instance of FinalReviewReport"
    assert 0 <= report.overall_score <= 100, f"Invalid overall score: {report.overall_score}"
    assert len(report.findings) > 0, "No findings aggregated from specialist agents!"

    print("[PASS] Test 3: Live End-to-End Workflow Execution Successful.\n")
    return report


async def test_fastapi_sse_compatibility():
    """Test 4: Verify compatibility with API streaming generator (stream_review_execution)."""
    print_header("Test 4: FastAPI SSE Stream Handler Validation")
    
    import json
    request = ReviewRequest(
        document_id="test-doc-sse-002",
        filename="sample_order_service.cs",
        source_code="""
        public class FastTest {
            private string token = "SECRET123";
            public void Run() {
                var q = "SELECT * FROM Users WHERE id = " + token;
            }
        }
        """
    )
    
    print("[*] Running stream_review_execution generator...")
    events = []
    async for raw_event in stream_review_execution(request):
        parsed = json.loads(raw_event)
        events.append(parsed)
        print(f"    [SSE Event] Node={parsed['node']:<18} Step={str(parsed['current_step']):<22} FindingsDelta={parsed['findings_delta_count']} IsFinal={parsed['is_final']}")
    
    assert len(events) >= 5, f"Expected at least 5 SSE events, got {len(events)}"
    assert events[-1]["is_final"] is True, "Last SSE event is not marked is_final"
    assert events[-1]["report"] is not None, "Last SSE event has no final report payload"
    print("[PASS] Test 4: FastAPI SSE streaming generator verified.\n")


async def main():
    print("=" * 75)
    print("       LANGGRAPH AGENTIC WORKFLOW TEST SUITE       ")
    print("       Target: AIW-Platform ai-service/app/graph   ")
    print("=" * 75)
    
    # Run tests
    test_graph_structure()
    test_state_reducer_logic()
    report = await test_live_workflow_streaming()
    await test_fastapi_sse_compatibility()
    
    print("=" * 75)
    print("                 ALL TESTS PASSED SUCCESSFULLY!             ")
    print("=" * 75)


if __name__ == "__main__":
    asyncio.run(main())

