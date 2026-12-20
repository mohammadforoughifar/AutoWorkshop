#!/usr/bin/env python3
"""Serve the standalone Samand 3D preview on port 5103.

The normal workshop website remains untouched.  The root URL of this
preview server opens samand-live.html while all other paths are served
from the existing wwwroot directory.
"""
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1] / "src" / "AutoWorkshop.Web" / "wwwroot"


class PreviewHandler(SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=str(ROOT), **kwargs)

    def _open_live_page_at_root(self):
        if self.path in ("", "/"):
            self.path = "/samand-live.html"

    def do_GET(self):
        self._open_live_page_at_root()
        super().do_GET()

    def do_HEAD(self):
        self._open_live_page_at_root()
        super().do_HEAD()


if __name__ == "__main__":
    server = ThreadingHTTPServer(("0.0.0.0", 5103), PreviewHandler)
    print("Samand live preview: http://0.0.0.0:5103/", flush=True)
    server.serve_forever()
