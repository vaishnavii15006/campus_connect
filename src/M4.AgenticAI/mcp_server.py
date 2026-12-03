"""
CampusConnect MCP Server (Model Context Protocol - JSON-RPC 2.0 over stdio).
Exposes CampusConnect REST endpoints and Student Handbook RAG as MCP tools for Microsoft Foundry Agents.
"""

from __future__ import annotations

import json
import os
import sys
import urllib.error
import urllib.request
from typing import Any

from rag_engine import StudentHandbookRag


class CampusConnectRestClient:
    def __init__(self, base_url: str | None = None, jwt_token: str | None = None) -> None:
        self.base_url = (base_url or os.getenv("CAMPUSCONNECT_API_URL") or "http://localhost:5200").rstrip("/")
        self.jwt_token = jwt_token or os.getenv("CAMPUSCONNECT_JWT_TOKEN")

    def get_json(self, path: str) -> dict[str, Any] | list[Any]:
        url = f"{self.base_url}{path}"
        headers = {"Accept": "application/json"}
        if self.jwt_token:
            headers["Authorization"] = f"Bearer {self.jwt_token}"
        req = urllib.request.Request(url, headers=headers, method="GET")
        try:
            with urllib.request.urlopen(req, timeout=8) as resp:
                return json.loads(resp.read().decode("utf-8"))
        except urllib.error.HTTPError as exc:
            return {"error": f"HTTP {exc.code} from {url}", "details": exc.read().decode("utf-8", errors="ignore")}
        except Exception as exc:
            return {"error": f"Unable to reach CampusConnect REST API at {url}: {exc}"}


class CampusConnectMcpServer:
    def __init__(self, rest_client: CampusConnectRestClient | None = None, rag: StudentHandbookRag | None = None) -> None:
        self.rest = rest_client or CampusConnectRestClient()
        self.rag = rag or StudentHandbookRag()

    def list_tools(self) -> list[dict[str, Any]]:
        return [
            {
                "name": "get_student_attendance",
                "description": "Calls GET /api/mvc/students/{rollNumber}/attendance (or Gateway /api/students/{rollNumber}/attendance-summary) to fetch per-course attendance.",
                "inputSchema": {
                    "type": "object",
                    "properties": {"roll_number": {"type": "string", "description": "Student roll number, e.g. CS2024001"}},
                    "required": ["roll_number"],
                },
            },
            {
                "name": "check_exam_eligibility",
                "description": "Calls GET /api/mvc/exams/eligibility/{rollNumber} to verify attendance >= 75%, GPA, and fee clearance.",
                "inputSchema": {
                    "type": "object",
                    "properties": {"roll_number": {"type": "string", "description": "Student roll number, e.g. CS2024002"}},
                    "required": ["roll_number"],
                },
            },
            {
                "name": "get_student_results_and_gpa",
                "description": "Calls GET /api/results/student/{rollNumber} to fetch published exam results and grades.",
                "inputSchema": {
                    "type": "object",
                    "properties": {"roll_number": {"type": "string", "description": "Student roll number"}},
                    "required": ["roll_number"],
                },
            },
            {
                "name": "search_student_handbook",
                "description": "Searches grounded CampusConnect policy documents (StudentHandbook.md, ExamAndAttendancePolicy.md).",
                "inputSchema": {
                    "type": "object",
                    "properties": {"query": {"type": "string", "description": "Policy question"}},
                    "required": ["query"],
                },
            },
        ]

    def call_tool(self, name: str, arguments: dict[str, Any]) -> dict[str, Any]:
        if name == "get_student_attendance":
            roll = str(arguments["roll_number"]).strip().upper()
            endpoint = "/api/students/{}/attendance-summary".format(roll) if os.getenv("CAMPUSCONNECT_USE_GATEWAY") == "1" else f"/api/mvc/students/{roll}/attendance"
            return {"tool": name, "data": self.rest.get_json(endpoint)}

        if name == "check_exam_eligibility":
            roll = str(arguments["roll_number"]).strip().upper()
            return {"tool": name, "data": self.rest.get_json(f"/api/mvc/exams/eligibility/{roll}")}

        if name == "get_student_results_and_gpa":
            roll = str(arguments["roll_number"]).strip().upper()
            return {"tool": name, "data": self.rest.get_json(f"/api/results/student/{roll}")}

        if name == "search_student_handbook":
            query = str(arguments["query"])
            hits = self.rag.retrieve(query, top_k=3)
            return {
                "tool": name,
                "matches": [
                    {"source": chunk.source, "heading": chunk.heading, "score": score, "content": chunk.content}
                    for chunk, score in hits
                ],
            }

        raise ValueError(f"Unknown MCP tool: {name}")

    def handle_jsonrpc(self, request: dict[str, Any]) -> dict[str, Any]:
        req_id = request.get("id")
        method = request.get("method")
        params = request.get("params") or {}

        if method == "initialize":
            return {
                "jsonrpc": "2.0",
                "id": req_id,
                "result": {
                    "protocolVersion": "2024-11-05",
                    "serverInfo": {"name": "campusconnect-mcp-server", "version": "1.0.0"},
                    "capabilities": {"tools": {}},
                },
            }

        if method == "tools/list":
            return {"jsonrpc": "2.0", "id": req_id, "result": {"tools": self.list_tools()}}

        if method == "tools/call":
            tool_name = params.get("name", "")
            tool_args = params.get("arguments") or {}
            output = self.call_tool(tool_name, tool_args)
            return {
                "jsonrpc": "2.0",
                "id": req_id,
                "result": {"content": [{"type": "text", "text": json.dumps(output, indent=2)}]},
            }

        return {"jsonrpc": "2.0", "id": req_id, "error": {"code": -32601, "message": f"Method not found: {method}"}}


def main() -> None:
    server = CampusConnectMcpServer()
    for line in sys.stdin:
        line = line.strip()
        if not line:
            continue
        req = json.loads(line)
        resp = server.handle_jsonrpc(req)
        sys.stdout.write(json.dumps(resp) + "\n")
        sys.stdout.flush()


if __name__ == "__main__":
    main()
