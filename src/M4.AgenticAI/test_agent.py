"""Unit and integration tests for M4 RAG, MCP Server, and Foundry Agent."""

from __future__ import annotations

import sys
import unittest
from pathlib import Path
from typing import Any

sys.path.insert(0, str(Path(__file__).resolve().parent))

from foundry_agent import CampusConnectFoundryAgent
from mcp_server import CampusConnectMcpServer, CampusConnectRestClient
from rag_engine import StudentHandbookRag


MOCK_STUDENTS: dict[str, dict[str, Any]] = {
    "CS2024001": {
        "attendance": {
            "studentId": 1,
            "rollNumber": "CS2024001",
            "fullName": "Aarav Sharma",
            "departmentCode": "CS",
            "overallPercentage": 85.0,
            "isEligibleForExams": True,
            "eligibilityReason": "Meets >= 75% attendance across all courses and fee clearance verified.",
            "courses": [
                {"courseCode": "CS301", "courseTitle": "Data Structures", "attendedClasses": 9, "totalClasses": 10, "percentage": 90.0, "meetsMinimum75": True}
            ],
        },
        "eligibility": {
            "rollNumber": "CS2024001",
            "studentName": "Aarav Sharma",
            "overallAttendancePercentage": 85.0,
            "currentGpa": 9.5,
            "feeCleared": True,
            "isEligible": True,
            "status": "ELIGIBLE",
            "reasons": ["Meets >= 75% attendance across all courses and fee clearance verified."],
            "courseBreakdown": [
                {"courseCode": "CS301", "courseTitle": "Data Structures", "attendedClasses": 9, "totalClasses": 10, "percentage": 90.0, "meetsMinimum75": True}
            ],
        },
    },
    "CS2024002": {
        "attendance": {
            "studentId": 2,
            "rollNumber": "CS2024002",
            "fullName": "Priya Patel",
            "departmentCode": "CS",
            "overallPercentage": 65.0,
            "isEligibleForExams": False,
            "eligibilityReason": "Attendance below 65% in one or more courses (debarred from condonation).",
            "courses": [
                {"courseCode": "CS301", "courseTitle": "Data Structures", "attendedClasses": 6, "totalClasses": 10, "percentage": 60.0, "meetsMinimum75": False}
            ],
        },
        "eligibility": {
            "rollNumber": "CS2024002",
            "studentName": "Priya Patel",
            "overallAttendancePercentage": 65.0,
            "currentGpa": 7.5,
            "feeCleared": True,
            "isEligible": False,
            "status": "NOT ELIGIBLE",
            "reasons": ["Attendance below 65% in one or more courses (debarred from condonation)."],
            "courseBreakdown": [
                {"courseCode": "CS301", "courseTitle": "Data Structures", "attendedClasses": 6, "totalClasses": 10, "percentage": 60.0, "meetsMinimum75": False}
            ],
        },
    },
}


class InMemoryCampusConnectRestClient(CampusConnectRestClient):
    """Routes REST requests in-memory to CampusConnect endpoint payloads during offline tests."""

    def get_json(self, path: str) -> dict[str, Any] | list[Any]:
        parts = path.strip("/").split("/")
        if len(parts) == 5 and parts[2] == "students" and parts[4] == "attendance":
            roll = parts[3].upper()
            return MOCK_STUDENTS.get(roll, {}).get("attendance", {"error": "Not found"})
        if len(parts) == 5 and parts[2] == "exams" and parts[3] == "eligibility":
            roll = parts[4].upper()
            return MOCK_STUDENTS.get(roll, {}).get("eligibility", {"error": "Not found"})
        return {"error": f"Unknown path {path}"}


class AgenticAiTests(unittest.TestCase):
    def setUp(self) -> None:
        self.mcp = CampusConnectMcpServer(InMemoryCampusConnectRestClient("http://localhost:5200"))

    def test_rag_retrieves_75_percent_attendance_rule(self) -> None:
        rag = StudentHandbookRag()
        results = rag.retrieve("What is the minimum attendance for exam eligibility?", top_k=2)
        self.assertGreater(len(results), 0)
        combined = " ".join(chunk.content for chunk, _ in results)
        self.assertIn("75%", combined)

    def test_mcp_jsonrpc_lists_four_tools(self) -> None:
        resp = self.mcp.handle_jsonrpc({"jsonrpc": "2.0", "id": 1, "method": "tools/list"})
        tools = resp["result"]["tools"]
        names = [t["name"] for t in tools]
        self.assertIn("get_student_attendance", names)
        self.assertIn("check_exam_eligibility", names)
        self.assertIn("get_student_results_and_gpa", names)
        self.assertIn("search_student_handbook", names)

    def test_mcp_jsonrpc_calls_attendance_tool(self) -> None:
        resp = self.mcp.handle_jsonrpc(
            {
                "jsonrpc": "2.0",
                "id": 2,
                "method": "tools/call",
                "params": {"name": "get_student_attendance", "arguments": {"roll_number": "CS2024001"}},
            }
        )
        payload = resp["result"]["content"][0]["text"]
        self.assertIn("CS2024001", payload)
        self.assertIn("85.0", payload)

    def test_foundry_agent_answers_eligible_student_end_to_end(self) -> None:
        agent = CampusConnectFoundryAgent(self.mcp)
        result = agent.run("What is my attendance and am I eligible for exams? Roll CS2024001")
        self.assertEqual(result["status"], "completed")
        self.assertTrue(result["is_eligible"])
        self.assertIn("ELIGIBLE", result["answer"])
        self.assertIn("75%", result["answer"])

    def test_foundry_agent_flags_shortage_student_and_confirmation_gate(self) -> None:
        agent = CampusConnectFoundryAgent(self.mcp)
        result = agent.run("What is my attendance and am I eligible for exams?", roll_number="CS2024002")
        self.assertEqual(result["status"], "completed")
        self.assertFalse(result["is_eligible"])
        self.assertIn("NOT ELIGIBLE", result["answer"])
        self.assertIn("Confirmation Gate", result["answer"])


if __name__ == "__main__":
    unittest.main()
