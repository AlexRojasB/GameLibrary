"""Offline checks of the production release files (spec 039). No network or deployment."""
from pathlib import Path
import os
import re
import subprocess
import unittest

ROOT = Path(__file__).resolve().parents[2]
VERSION = re.search(r'"version": "([^"]+)"', (ROOT / "src/frontend/package.json").read_text())[1]
VALID = {
    "VERSION": VERSION, "MIGRATIONS_APPLIED": "true", "API_URL": "https://api.example.com",
    "WEB_DOMAIN": "games.example.com", "NEON_AUTH_URL": "https://auth.example.com/neondb/auth",
    "RAILWAY_SERVICE_ID": "service", "VERCEL_ORG_ID": "team", "VERCEL_PROJECT_ID": "project",
}


def check(**changes):
    env = {"PATH": os.environ["PATH"], **VALID, **changes}
    return subprocess.run(["bash", str(ROOT / "deploy/production/check-release.sh")],
                          env=env, capture_output=True, text=True)


class ProductionReleaseTests(unittest.TestCase):
    def test_complete_release_passes(self):
        result = check()
        self.assertEqual(result.returncode, 0, result.stdout + result.stderr)

    def test_missing_or_wrong_values_stop_the_release(self):
        cases = [(name, "") for name in VALID] + [
            ("VERSION", "0.0.1"), ("MIGRATIONS_APPLIED", "false"), ("API_URL", "http://api.example.com"),
            ("API_URL", "https://api.example.com/path"), ("WEB_DOMAIN", "https://games.example.com"),
        ]
        for name, value in cases:
            with self.subTest(name=name, value=value):
                self.assertEqual(check(**{name: value}).returncode, 1)

    def test_qa_targets_stop_the_release(self):
        qa = (ROOT / ".github/workflows/deploy-qa.yml").read_text()
        names = {"QA_API_URL": "API_URL", "QA_WEB_ALIAS": "WEB_DOMAIN", "QA_NEON_AUTH_URL": "NEON_AUTH_URL",
                 "RAILWAY_SERVICE_ID": "RAILWAY_SERVICE_ID", "VERCEL_PROJECT_ID": "VERCEL_PROJECT_ID"}
        for source, target in names.items():
            with self.subTest(target=target):
                value = re.search(rf"^  {source}: (\S+)$", qa, re.MULTILINE)[1]
                result = check(**{target: value})
                self.assertEqual(result.returncode, 1)
                self.assertIn("points to QA", result.stdout)

    def test_workflow_is_manual_and_only_from_main(self):
        workflow = (ROOT / ".github/workflows/deploy-production.yml").read_text()
        triggers = workflow[workflow.index("\non:\n"):workflow.index("\npermissions:")]
        self.assertEqual(re.findall(r"^  (\w+):", triggers, re.MULTILINE), ["workflow_dispatch"])
        self.assertIn("if: github.ref == 'refs/heads/main'", workflow)

    def test_image_bounds_memory_keeps_log_policy_and_leaves_steam_linking_locked(self):
        dockerfile = (ROOT / "deploy/production/Dockerfile").read_text()
        self.assertIn("DOTNET_GCHeapHardLimit=0xC800000", dockerfile)
        self.assertIn("MALLOC_ARENA_MAX=2", dockerfile)
        self.assertIn("USER $APP_UID", dockerfile)
        self.assertNotIn("SteamLinkingQaEligible=true", dockerfile)
        self.assertNotIn("dotnet ef", dockerfile)
        # Without this file the API logs every SQL command.
        ignore = (ROOT / "deploy/production/Dockerfile.dockerignore").read_text().splitlines()
        self.assertGreater(ignore.index("!src/backend/GameLibrary.Api/appsettings.Production.json"),
                           ignore.index("**/appsettings.*.json"))


if __name__ == "__main__":
    unittest.main()
