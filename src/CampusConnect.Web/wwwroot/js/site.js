// CampusConnect client-side helpers: Ajax live filtering & MinimumAge unobtrusive validator

document.addEventListener("DOMContentLoaded", () => {
    const studentSearchInput = document.getElementById("studentSearchInput");
    const studentDeptSelect = document.getElementById("studentDeptSelect");
    const studentTableContainer = document.getElementById("studentTableContainer");

    if (studentSearchInput && studentDeptSelect && studentTableContainer) {
        let timer;
        const triggerSearch = () => {
            clearTimeout(timer);
            timer = setTimeout(async () => {
                const q = encodeURIComponent(studentSearchInput.value || "");
                const dept = encodeURIComponent(studentDeptSelect.value || "");
                const res = await fetch(`/Students/SearchAjax?q=${q}&departmentId=${dept}`);
                if (res.ok) {
                    studentTableContainer.innerHTML = await res.text();
                }
            }, 220);
        };
        studentSearchInput.addEventListener("input", triggerSearch);
        studentDeptSelect.addEventListener("change", triggerSearch);
    }

    const shortageDeptSelect = document.getElementById("shortageDeptSelect");
    const shortageThresholdInput = document.getElementById("shortageThresholdInput");
    const shortageTableContainer = document.getElementById("shortageTableContainer");

    if (shortageDeptSelect && shortageThresholdInput && shortageTableContainer) {
        const triggerShortageFilter = async () => {
            const dept = encodeURIComponent(shortageDeptSelect.value || "");
            const threshold = encodeURIComponent(shortageThresholdInput.value || "75");
            const res = await fetch(`/Attendance/FilterShortageAjax?departmentId=${dept}&threshold=${threshold}`);
            if (res.ok) {
                shortageTableContainer.innerHTML = await res.text();
            }
        };
        shortageDeptSelect.addEventListener("change", triggerShortageFilter);
        shortageThresholdInput.addEventListener("change", triggerShortageFilter);
    }
});
