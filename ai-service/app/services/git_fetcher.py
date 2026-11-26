import os
import shutil
import stat
import tempfile
import uuid
from collections.abc import Generator
from contextlib import contextmanager
from git import Repo, GitCommandError


def _handle_remove_readonly(func, path, exc_info):
    """Windows fix: Git pack/index files are marked read-only and block shutil.rmtree."""
    os.chmod(path, stat.S_IWRITE)
    func(path)


@contextmanager
def ephemeral_repo_clone(
    repo_url: str,
    branch: str = "main",
    token: str | None = None,
) -> Generator[str, None, None]:
    """
    Shallow-clones (--depth 1) a Git repository into the OS %TEMP% folder
    and guarantees immediate deletion upon exit, enforcing zero-retention code security.
    """
    if not repo_url.startswith(("https://", "http://")):
        raise ValueError("Only HTTP(S) repository URLs are permitted for ephemeral cloning.")

    temp_dir = os.path.join(tempfile.gettempdir(), f"aiw-audit-{uuid.uuid4().hex}")
    auth_url = (
        repo_url.replace("https://", f"https://x-access-token:{token}@", 1)
        if token
        else repo_url
    )

    try:
        Repo.clone_from(
            url=auth_url,
            to_path=temp_dir,
            branch=branch,
            depth=1,
            single_branch=True,
        )
        yield temp_dir
    except GitCommandError as ex:
        # Strip token from error message so credentials never leak into logs
        sanitized_msg = str(ex).replace(token, "***") if token else str(ex)
        raise RuntimeError(f"Failed to shallow-clone repository branch '{branch}': {sanitized_msg}") from None
    finally:
        if os.path.exists(temp_dir):
            shutil.rmtree(temp_dir, onerror=_handle_remove_readonly)