import os
from pydantic_settings import BaseSettings

class Settings(BaseSettings):
    OLLAMA_BASE_URL: str = os.getenv("OLLAMA_BASE_URL", "http://localhost:11434")
    LLM_PROVIDER: str = os.getenv("LLM_PROVIDER", "ollama")
    CODE_MODEL: str = os.getenv("CODE_MODEL", "qwen2.5:3b")
    PLANNER_MODEL: str = os.getenv("PLANNER_MODEL", "qwen2.5:3b")
    INTERNAL_API_KEY: str = os.getenv("INTERNAL_API_KEY", "dev-internal-secret-key")

settings = Settings()