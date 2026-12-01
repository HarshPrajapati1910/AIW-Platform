from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    # 1. Exact original prototype settings (unchanged defaults & types)
    app_name: str = "AIW AI Service"
    ollama_base_url: str = "http://localhost:11434"
    model_name: str = "qwen2.5:3b"
    temperature: float = 0.1
    request_timeout_seconds: float = 180.0

    # 2. MVP1 & future-proof LLM routing settings (set via AIW_* in .env)
    llm_provider: str = "ollama"
    code_model: str = "qwen2.5:3b"
    planner_model: str = "qwen2.5:3b"
    llm_api_key: str | None = None
    llm_api_base: str | None = None
    llm_api_version: str | None = None
    internal_api_key: str = "dev-internal-secret-key"

    model_config = SettingsConfigDict(
        env_file=".env",
        env_file_encoding="utf-8",
        env_prefix="AIW_",
        extra="ignore",
    )

    # 3. Uppercase compatibility properties for llm_factory.py & planner_routes.py
    @property
    def OLLAMA_BASE_URL(self) -> str:
        return self.ollama_base_url

    @property
    def LLM_PROVIDER(self) -> str:
        return self.llm_provider

    @property
    def CODE_MODEL(self) -> str:
        return self.code_model

    @property
    def PLANNER_MODEL(self) -> str:
        return self.planner_model

    @property
    def INTERNAL_API_KEY(self) -> str:
        return self.internal_api_key


settings = Settings()