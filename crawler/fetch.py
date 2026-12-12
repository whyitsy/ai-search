"""Low-rate HTTP fetcher.

The test site runs on PHP without page caching, so every request costs it real
work.  This fetcher is deliberately boring: one request at a time, a randomised
gap between requests, a short retry budget, and a request counter that is
printed at the end of a run.
"""

from __future__ import annotations

import random
import time

import requests

DEFAULT_UA = (
    "AITestSearchBot/1.0 (one-off evaluation crawl; low rate; "
    "no redistribution)"
)


class Fetcher:
    def __init__(
        self,
        min_delay: float = 1.2,
        max_delay: float = 2.0,
        timeout: int = 25,
        retries: int = 2,
        user_agent: str = DEFAULT_UA,
    ) -> None:
        self._session = requests.Session()
        self._session.headers.update(
            {"User-Agent": user_agent, "Accept-Language": "en-US,en;q=0.9"}
        )
        self._min_delay = min_delay
        self._max_delay = max_delay
        self._timeout = timeout
        self._retries = retries
        self.requests_made = 0
        self.bytes_downloaded = 0

    def get(self, url: str) -> str:
        last_error: Exception | None = None
        for attempt in range(self._retries + 1):
            if attempt:
                # back off harder than the normal gap
                time.sleep(3.0 * attempt + random.uniform(0.0, 1.0))
            time.sleep(random.uniform(self._min_delay, self._max_delay))
            try:
                response = self._session.get(url, timeout=self._timeout)
                self.requests_made += 1
                self.bytes_downloaded += len(response.content)
                response.raise_for_status()
                if not response.encoding or response.encoding.lower() == "iso-8859-1":
                    response.encoding = "utf-8"
                return response.text
            except Exception as exc:  # noqa: BLE001 - retry on anything transient
                last_error = exc
        raise RuntimeError(f"fetch failed after {self._retries + 1} tries: {url}: {last_error}")

    def summary(self) -> str:
        return (
            f"requests={self.requests_made} "
            f"bytes={self.bytes_downloaded / 1024:.1f}KB"
        )
