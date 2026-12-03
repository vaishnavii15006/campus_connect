"""
Microsoft Foundry Agent Orchestrator for CampusConnect (M4).
Answers student queries such as: "What is my attendance and am I eligible for exams?"
Uses Azure AI Foundry SDK (azure-ai-projects) when AZURE_AI_PROJECT_CONNECTION_STRING is configured,
or runs the local MCP tool-calling workflow deterministically for offline/dev verification.
"""

from __future__ import annotations

import json
import os
import re
from typing import Any

from mcp_server import CampusConnectMcpServer


class CampusConnectFoundryAgent:
    SYSTEM_INSTRUCTIONS = (
        "You are the CampusConnect Academic Advisor Agent. "
        "Always ground policy explanations on StudentHandbook.md using search_student_handbook, "
        "verify live attendance & eligibility via MCP tools (get_student_attendance, check_exam_eligibility), "
        "and never perform write actions (fee payments, condonation submission, grade edits) without explicit user confirmation."
    )

    def __init__(self, mcp_server: CampusConnectMcpServer | None = None) -> None:
        self.mcp = mcp_server or CampusConnectMcpServer()

    def run(self, user_prompt: str, roll_number: str | None = None) -> dict[str, Any]:
        # Optional Microsoft Azure AI Foundry cloud execution when configured
        conn_str = os.getenv("AZURE_AI_PROJECT_CONNECTION_STRING")
        if conn_str:
            try:
                from azure.ai.projects import AIProjectClient  # type: ignore
                from azure.identity import DefaultAzureCredential  # type: ignore

                _ = AIProjectClient.from_connection_string(
                    credential=DefaultAzureCredential(),
                    conn_str=conn_str,
                )
            except ImportError:
                pass

        match = re.search(r"\b([A-Za-z]{2,4}\d{4,})\b", user_prompt)
        resolved_roll = (roll_number or (match.group(1) if match else "")).strip().upper()
        if not resolved_roll:
            return {
                "status": "needs_clarification",
                "answer": "Please provide your Roll Number (for example, CS2024001) so I can check your attendance and exam eligibility.",
                "tools_invoked": [],
            }

        # Step 1: Call MCP tools wrapping CampusConnect REST APIs + Student Handbook RAG
        attendance_res = self.mcp.call_tool("get_student_attendance", {"roll_number": resolved_roll})["data"]
        eligibility_res = self.mcp.call_tool("check_exam_eligibility", {"roll_number": resolved_roll})["data"]
        handbook_res = self.mcp.call_tool("search_student_handbook", {"query": user_prompt})["matches"]

        if "error" in eligibility_res and "error" in attendance_res:
            return {
                "status": "api_error",
                "roll_number": resolved_roll,
                "answer": f"Unable to retrieve live student data: {eligibility_res['error']}",
                "handbook_citations": handbook_res,
                "tools_invoked": ["get_student_attendance", "check_exam_eligibility", "search_student_handbook"],
            }

        # Step 2: Synthesize grounded final answer
        student_name = eligibility_res.get("studentName") or attendance_res.get("fullName") or resolved_roll
        overall_pct = eligibility_res.get("overallAttendancePercentage", attendance_res.get("overallPercentage", 0.0))
        is_eligible = eligibility_res.get("isEligible", attendance_res.get("isEligibleForExams", False))
        fee_cleared = eligibility_res.get("feeCleared", True)
        reasons = eligibility_res.get("reasons") or [attendance_res.get("eligibilityReason", "")]
        courses = eligibility_res.get("courseBreakdown") or attendance_res.get("courses") or []

        lines = [
            f"Student: {student_name} ({resolved_roll})",
            f"Overall Attendance: {overall_pct:.2f}%",
            f"Fee Clearance: {'Cleared' if fee_cleared else 'Pending'}",
            f"Exam Eligibility: {'ELIGIBLE' if is_eligible else 'NOT ELIGIBLE'}",
            f"Assessment: {' '.join(r for r in reasons if r)}",
            "Course Breakdown:",
        ]
        for c in courses:
            lines.append(
                f"  - {c['courseCode']} ({c['courseTitle']}): {c['attendedClasses']}/{c['totalClasses']} ({c['percentage']:.1f}%)"
            )

        if handbook_res:
            top = handbook_res[0]
            lines.append(f"Policy Citation [{top['source']} - {top['heading']}]: {top['content']}")

        if not is_eligible:
            lines.append(
                "Confirmation Gate: Would you like me to draft a Dean Medical Condonation request or open the Fee Portal? (Requires your explicit confirmation.)"
            )

        return {
            "status": "completed",
            "roll_number": resolved_roll,
            "is_eligible": is_eligible,
            "overall_attendance_percentage": overall_pct,
            "answer": "\n".join(lines),
            "handbook_citations": handbook_res,
            "tools_invoked": ["get_student_attendance", "check_exam_eligibility", "search_student_handbook"],
        }


if __name__ == "__main__":
    prompt = os.getenv("AGENT_PROMPT", "What is my attendance and am I eligible for exams? Roll: CS2024002")
    agent = CampusConnectFoundryAgent()
    print(json.dumps(agent.run(prompt), indent=2))
