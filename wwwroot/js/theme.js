(() => {
    const root = document.documentElement;
    const preferredTheme = root.dataset.preferredTheme || "system";
    const systemTheme = window.matchMedia("(prefers-color-scheme: dark)");

    function applyTheme() {
        const darkMode = preferredTheme === "dark"
            || (preferredTheme === "system" && systemTheme.matches);
        root.dataset.bsTheme = darkMode ? "dark" : "light";
    }

    applyTheme();
    systemTheme.addEventListener("change", applyTheme);
})();
