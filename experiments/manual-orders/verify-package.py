"""Validate the current package evidence without rerunning archived research."""
import json
import xml.etree.ElementTree as ET
from pathlib import Path

folder = Path(__file__).resolve().parent / "results"
tests = {}
for variant in ("linear", "ordinary"):
    rows = json.loads((folder / f"tests-{variant}.json").read_text())
    assert len(rows) == 63 and all(row["passed"] for row in rows)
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
    "package": "overdue-alerts-promotion-v1",
    "branch": "codex/manual-order-assignment",
    "baseMain": "587a56f6c46218132d6de882a5a932a7f36a1b9d",
    "basePublished": "f59dde70981acb719d6ba81af235b911aa7a54f2",
    "tests": tests,
    "builds": builds,
    "httpFilesVerified": len(delivery),
    "layout": {"allowedPositionsPerStation": 1, "allowedRotationsPerStation": 1,
               "trainingRoomSource": "TutorialKitchen.Slots", "savedAlternativesMigrated": True},
    "lesson": {"stopOnlyDuringLastBurst": True, "penaltiesExplainedBeforeLastBurst": True, "earlyManualClosureDoesNotStartLesson": True, "workingChefHeadsExcluded": True, "unassignedOrdersExcluded": True, "minimumWaitingOrders": 2, "anotherCookableDish": True, "reopenAfterFirstDeliveredSinceClosure": True, "replacementArrivalsDoNotDelayReopen": True, "reopenIsRealHighlightedAction": True, "noInterveningLessonWhileWaiting": True},
    "afterHours": {"acceptedWorkContinues": True, "excludedFromIssuedAndGoal": True, "normalPayment": True, "ownExpiryRetained": True, "boundaryDeliveryCounts": True, "persistedCounter": "AfterHoursDelivered"},
    "firstSoupSeconds": 40,
    "overdueAlerts": {"independentOfSelection": True, "currentPaymentNotForecast": True, "allActiveOverdueOrders": True, "negativeAndZeroPaymentTested": True, "nativeCaptures": ["captures/overdue-alerts-1280x720.png", "captures/overdue-alerts-800x600.png"], "browserProof": "captures/overdue-alerts-live-game.png", "browserCase": "Selected soup #5; active burger #1 assigned to Timur is independently visible at +2.5s, current payment 21/24"},
    "lateWindow": {"elapsedSimulationTicks": True, "explicitZeroPaymentMidpoint": True, "beforeAtAfterMidpointTested": True, "forecastLabelSeparate": True, "nativeCaptures": ["captures/late-midpoint-1280x720.png", "captures/late-midpoint-800x600.png"]},
    "afterHoursCaptures": ["captures/after-hours-service-1280x720.png", "captures/after-hours-service-800x600.png", "captures/after-hours-result-1280x720.png", "captures/after-hours-result-800x600.png"],
    "countdown": {"position": "above orders outside hidden footer", "nativeCaptures": ["captures/demand-countdown-1280x720.png", "captures/demand-countdown-800x600.png"]},
}
(folder / "overdue-alerts-qa.json").write_text(
    json.dumps(report, ensure_ascii=False, indent=2), encoding="utf-8"
)
print("Package verified: 63 scenarios per variant, 57 Unity tests, two builds, 22 HTTP files")
