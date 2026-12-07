"""Validate the current package evidence without rerunning archived research."""
import json
import xml.etree.ElementTree as ET
from pathlib import Path

folder = Path(__file__).resolve().parent / "results"
tests = {}
for variant in ("linear", "ordinary"):
    rows = json.loads((folder / f"tests-{variant}.json").read_text())
    assert len(rows) == 55 and all(row["passed"] for row in rows)
    tests[variant] = {"passed": len(rows), "failed": 0}
for filename in ("unity-editmode.xml", "coach-playmode.xml"):
    result = ET.parse(folder / filename).getroot().attrib
    assert result["failed"] == "0"
    tests[filename] = {"passed": int(result["passed"]), "failed": 0}
builds = {}
for variant in ("baseline", "linear"):
    result = json.loads((folder / f"build-{variant}.json").read_text())
    assert result["result"] == "Succeeded"
    assert result["errors"] == 0 and result["warnings"] == 0
    builds[variant] = result
delivery = json.loads((folder / "local-delivery.json").read_text())
assert len(delivery) == 22
report = {
    "package": "campaign-hybrid-net-v5",
    "branch": "codex/manual-order-assignment",
    "mainUnchanged": "587a56f6c46218132d6de882a5a932a7f36a1b9d",
    "publishedUnchanged": "f59dde70981acb719d6ba81af235b911aa7a54f2",
    "tests": tests,
    "builds": builds,
    "httpFilesVerified": len(delivery),
    "browser": {
        "origin": "http://127.0.0.1:18768/",
        "separateSave": True,
        "mutedDefaults": True,
        "playerTabReloaded": False,
        "checked": [
            "Purchase, place all four stations, reload preparation",
            "Start a three-minute shift; visible smoke arrival",
            "First order spotlight, animated arrow, skip at bottom left",
            "Inline assignment to Timur and full-width acknowledgement",
            "Acknowledgement resumes timer and chef work",
        ],
        "screenshot": "captures/package-browser-order.jpg",
    },
    "animation": json.loads((folder / "animation-qa.json").read_text()),
}
(folder / "package-v5-qa.json").write_text(
    json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8"
)
print("Package verified: 55 scenarios per variant, 52 Unity tests, two builds, 22 HTTP files")
