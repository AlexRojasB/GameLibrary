"""Offline checks of the QA image files (spec 039)."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[2]


class QaImageTests(unittest.TestCase):
    def test_production_settings_are_re_included_after_the_general_exclusion(self):
        # Without this file the API logs every SQL command.
        ignore = (ROOT / "deploy/qa/Dockerfile.application.dockerignore").read_text().splitlines()
        self.assertGreater(ignore.index("!src/backend/GameLibrary.Api/appsettings.Production.json"),
                           ignore.index("**/appsettings.*.json"))

    def test_runtime_memory_is_bounded(self):
        dockerfile = (ROOT / "deploy/qa/Dockerfile.application").read_text()
        self.assertIn("DOTNET_GCHeapHardLimit=0xC800000", dockerfile)
        self.assertIn("MALLOC_ARENA_MAX=2", dockerfile)


if __name__ == "__main__":
    unittest.main()
