from typing import Any
from langchain_core.language_models.chat_models import BaseChatModel
from langchain_ollama import ChatOllama
from app.config import settings


def get_chat_model(
    task_type: str = "code",
    byok_config: dict[str, Any] | None = None,
    json_mode: bool = True,
) -> BaseChatModel:
    """
    Central LLM abstraction (Ports & Adapters).
    - task_type: 'code' (uses CODE_MODEL) or 'planner' (uses PLANNER_MODEL)
    - byok_config: Optional tenant-level cloud credentials passed from .NET backend
    """
    config = byok_config or {}
    provider = config.get("provider", settings.LLM_PROVIDER).lower()

    if provider == "ollama":
        model_name = (
            config.get("model")
            or (settings.CODE_MODEL if task_type == "code" else settings.PLANNER_MODEL)
        )
        return ChatOllama(
            model=model_name,
            base_url=config.get("base_url", settings.OLLAMA_BASE_URL),
            temperature=0.1,
            format="json" if json_mode else None,
        )

    # Enterprise Cloud Drop-in Hooks (Zero changes to LangGraph agents):
    # if provider == "openai":
    #     from langchain_openai import ChatOpenAI
    #     return ChatOpenAI(model=config["model"], api_key=config["api_key"], temperature=0.1)
    # if provider == "azure_openai":
    #     from langchain_openai import AzureChatOpenAI
    #     return AzureChatOpenAI(...)

    raise ValueError(f"Unsupported LLM provider: '{provider}'")

class LLMFactory:
    """Backward-compatible facade for existing prototype agents and startup checks."""

    @staticmethod
    def get_json_llm(
        task_type: str = "code",
        byok_config: dict[str, Any] | None = None,
    ) -> BaseChatModel:
        return get_chat_model(task_type=task_type, byok_config=byok_config, json_mode=True)

    @staticmethod
    def get_text_llm(
        task_type: str = "code",
        byok_config: dict[str, Any] | None = None,
    ) -> BaseChatModel:
        return get_chat_model(task_type=task_type, byok_config=byok_config, json_mode=False)