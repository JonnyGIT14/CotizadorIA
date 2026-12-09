// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

(() => {
    const navigationReturnUrl = document.querySelector('meta[name="navigation-return-url"]')?.content
        || new URLSearchParams(window.location.search).get("returnUrl");

    function localUrl(value) {
        if (!value || value.startsWith("//")) {
            return null;
        }

        try {
            const url = new URL(value, window.location.origin);
            return url.origin === window.location.origin
                ? `${url.pathname}${url.search}${url.hash}`
                : null;
        } catch {
            return null;
        }
    }

    function currentPageUrl() {
        return `${window.location.pathname}${window.location.search}${window.location.hash}`;
    }

    function pageUrlWithoutReturnUrl(value) {
        const url = new URL(value, window.location.origin);
        url.searchParams.delete("returnUrl");
        url.searchParams.delete("ReturnUrl");
        return `${url.pathname}${url.search}${url.hash}`;
    }

    const returnContext = localUrl(navigationReturnUrl);
    const referrer = localUrl(document.referrer);
    const currentPageWithoutReturnUrl = pageUrlWithoutReturnUrl(window.location.href);
    const fallbackReturnUrl = returnContext
        || (referrer && pageUrlWithoutReturnUrl(referrer) !== currentPageWithoutReturnUrl ? referrer : null);

    function updateNavigationReturnUrls() {
        const returnUrl = currentPageUrl();
        if (returnUrl.length <= 1800) {
            document.querySelectorAll("a[href]").forEach(link => {
                if (link.hasAttribute("data-history-back")) {
                    if (fallbackReturnUrl) {
                        link.href = fallbackReturnUrl;
                    }
                    return;
                }

                if (link.hasAttribute("data-no-return-url") || link.hasAttribute("download")) {
                    return;
                }

                try {
                    const target = new URL(link.href);
                    if (target.origin !== window.location.origin) {
                        return;
                    }

                    if (pageUrlWithoutReturnUrl(target.href) === currentPageWithoutReturnUrl) {
                        target.searchParams.delete("returnUrl");
                        target.searchParams.delete("ReturnUrl");
                        link.href = target.href;
                        return;
                    }

                    if (link.dataset.returnUrlGenerated === "true") {
                        target.searchParams.set("returnUrl", returnUrl);
                    } else if (!target.searchParams.has("returnUrl")) {
                        target.searchParams.set("returnUrl", returnUrl);
                        link.dataset.returnUrlGenerated = "true";
                    }

                    if (target.href.length <= 7000) {
                        link.href = target.href;
                    }
                } catch {
                    return;
                }
            });
        }

        if (fallbackReturnUrl) {
            document.querySelectorAll('form:not([data-no-return-url])').forEach(form => {
                if (form.querySelector('input[name="returnUrl"], input[name="ReturnUrl"]')) {
                    return;
                }

                const input = document.createElement("input");
                input.type = "hidden";
                input.name = "returnUrl";
                input.value = fallbackReturnUrl;
                form.append(input);
            });
        }
    }

    window.refreshNavigationReturnUrls = updateNavigationReturnUrls;
    updateNavigationReturnUrls();
})();

document.addEventListener("wheel", (event) => {
    if (!(event.target instanceof Element)) {
        return;
    }

    const numberInput = event.target.closest('input[type="number"]');
    if (numberInput) {
        numberInput.blur();
    }
}, { capture: true });

window.scrollToPageTop = () => window.scrollTo({ top: 0, behavior: "smooth" });

(() => {
    const pageSizes = [5, 10, 15, 20, 25, 30];
    const paginationStates = new WeakMap();

    document.addEventListener("click", event => {
        if (!(event.target instanceof Element)) {
            return;
        }

        const button = event.target.closest("[data-confirm-action]");
        if (button && !window.confirm(button.dataset.confirmMessage || "")) {
            event.preventDefault();
        }
    });

    document.querySelectorAll("form[data-confirm-submit]").forEach(form => {
        form.addEventListener("submit", event => {
            if (!window.confirm(form.dataset.confirmMessage || "")) {
                event.preventDefault();
            }
        });
    });

    function getItems(container) {
        return Array.from(container.children)
            .filter(item => !item.hasAttribute("data-pagination-empty"));
    }

    function getPageItems(pageCount, currentPage) {
        if (pageCount <= 7) {
            return Array.from({ length: pageCount }, (_, index) => index);
        }

        if (currentPage <= 3) {
            return [0, 1, 2, 3, 4, "ellipsis", pageCount - 1];
        }

        if (currentPage >= pageCount - 4) {
            return [0, "ellipsis", pageCount - 5, pageCount - 4, pageCount - 3, pageCount - 2, pageCount - 1];
        }

        return [0, "ellipsis", currentPage - 1, currentPage, currentPage + 1, "ellipsis", pageCount - 1];
    }

    function readSavedPagination(label) {
        try {
            const saved = JSON.parse(new URL(window.location.href).searchParams.get("__listPagination") || "{}");
            return saved[label] ?? null;
        } catch {
            return null;
        }
    }

    function readSavedListState(parameter, label) {
        try {
            const saved = JSON.parse(new URL(window.location.href).searchParams.get(parameter) || "{}");
            return saved[label] ?? null;
        } catch {
            return null;
        }
    }

    function saveListState(parameter, label, value, isEmpty) {
        const url = new URL(window.location.href);
        let saved = {};
        try {
            saved = JSON.parse(url.searchParams.get(parameter) || "{}");
        } catch {
            saved = {};
        }

        if (isEmpty) {
            delete saved[label];
        } else {
            saved[label] = value;
        }

        const nextValue = Object.keys(saved).length > 0 ? JSON.stringify(saved) : null;
        if (url.searchParams.get(parameter) === nextValue) {
            return;
        }

        if (nextValue) {
            url.searchParams.set(parameter, nextValue);
        } else {
            url.searchParams.delete(parameter);
        }

        window.history.replaceState(window.history.state, "", url);
        window.refreshNavigationReturnUrls?.();
    }

    function initializeListPagination(container) {
        if (paginationStates.has(container)) {
            return paginationStates.get(container);
        }

        if (getItems(container).length === 0) {
            return null;
        }

        const label = container.dataset.paginationLabel || "elementos";
        const requestedPageSize = Number(container.dataset.paginationPageSize);
        const initialPageSize = Number.isInteger(requestedPageSize) && requestedPageSize > 0
            ? requestedPageSize
            : 10;
        const fixedPageSize = container.dataset.paginationFixedPageSize === "true";
        const availablePageSizes = fixedPageSize ? [initialPageSize] : pageSizes;
        const saved = readSavedPagination(label);
        const savedSearch = readSavedListState("__listSearch", label);
        const savedSort = readSavedListState("__listSort", label);
        const restoredPageSize = fixedPageSize
            ? initialPageSize
            : availablePageSizes.includes(saved?.pageSize) ? saved.pageSize : initialPageSize;
        const controls = document.createElement("div");
        controls.className = "list-pagination-controls d-flex flex-column flex-sm-row justify-content-between align-items-sm-center gap-2 my-2";

        const table = container.closest("table");
        const searchLabelText = document.body.dataset.tableSearchLabel || "Buscar en la tabla";
        const searchInput = document.createElement("input");
        searchInput.type = "search";
        searchInput.className = "form-control form-control-sm list-table-search";
        searchInput.setAttribute("aria-label", searchLabelText);
        searchInput.placeholder = document.body.dataset.tableSearchPlaceholder || searchLabelText;
        searchInput.value = typeof savedSearch === "string" ? savedSearch : "";
        const searchLabel = document.createElement("label");
        searchLabel.className = "list-table-search-label";
        searchLabel.textContent = searchLabelText;
        searchLabel.append(searchInput);

        const sizeLabel = document.createElement("label");
        sizeLabel.className = "d-flex align-items-center gap-2 small mb-0";
        const sizeLabelText = document.createElement("span");
        sizeLabelText.textContent = document.body.dataset.tableShow || "Mostrar";

        const sizeSelect = document.createElement("select");
        sizeSelect.className = "form-select form-select-sm w-auto";
        sizeSelect.setAttribute(
            "aria-label",
            `${document.body.dataset.tablePageSize || "Elementos por página"} ${label}`);
        availablePageSizes.forEach(size => {
            const option = document.createElement("option");
            option.value = String(size);
            option.textContent = String(size);
            option.selected = size === restoredPageSize;
            sizeSelect.append(option);
        });

        const sizeSuffix = document.createElement("span");
        sizeSuffix.textContent = document.body.dataset.tablePerPage || "por página";
        sizeLabel.append(sizeLabelText, sizeSelect, sizeSuffix);

        const summary = document.createElement("span");
        summary.className = "small text-muted";
        summary.setAttribute("aria-live", "polite");

        const pagination = document.createElement("nav");
        pagination.setAttribute(
            "aria-label",
            `${document.body.dataset.tablePaginationLabel || "Paginación de"} ${label}`);
        pagination.className = "d-flex align-items-center gap-1";

        const insertionPoint = table ? table.parentElement : container;
        insertionPoint.insertAdjacentElement("afterend", controls);
        if (table) {
            controls.append(searchLabel);
        }
        if (!fixedPageSize) {
            controls.append(sizeLabel);
        }
        controls.append(summary, pagination);

        const state = {
            page: Number.isInteger(saved?.page) && saved.page >= 0 ? saved.page : 0,
            pageSize: restoredPageSize,
            search: searchInput.value.trim().toLocaleLowerCase(),
            sort: savedSort && Number.isInteger(savedSort.column) && savedSort.column >= 0
                ? { column: savedSort.column, descending: savedSort.descending === true }
                : null,
            render: null
        };

        function allItems() {
            return getItems(container);
        }

        function applySort() {
            if (!table || !state.sort) {
                return;
            }

            const collator = new Intl.Collator(document.documentElement.lang || undefined, {
                numeric: true,
                sensitivity: "base"
            });
            const items = allItems().slice().sort((left, right) => {
                const leftText = left.cells[state.sort.column]?.textContent.trim() || "";
                const rightText = right.cells[state.sort.column]?.textContent.trim() || "";
                const comparison = collator.compare(leftText, rightText);
                return state.sort.descending ? -comparison : comparison;
            });
            items.forEach(item => container.append(item));
        }

        function setupSortableHeaders() {
            const headers = table?.tHead?.rows[0]?.cells;
            if (!headers) {
                return;
            }

            Array.from(headers).forEach((header, column) => {
                if (!header.textContent.trim() || header.querySelector("a, button, input, select")) {
                    return;
                }

                header.setAttribute("aria-sort", "none");
                header.classList.add("sortable-column");
                const button = document.createElement("button");
                button.type = "button";
                button.className = "table-sort-button";
                button.setAttribute(
                    "aria-label",
                    `${document.body.dataset.tableSortLabel || "Ordenar por"} ${header.textContent.trim()}`);
                Array.from(header.childNodes).forEach(node => button.append(node));
                const indicator = document.createElement("span");
                indicator.className = "sort-indicator ms-1";
                indicator.setAttribute("aria-hidden", "true");
                header.append(button, indicator);

                function sort() {
                    state.sort = state.sort?.column === column
                        ? { column, descending: !state.sort.descending }
                        : { column, descending: false };
                    applySort();
                    state.page = 0;
                    state.render();
                    saveListState("__listSort", label, state.sort, false);
                }

                button.addEventListener("click", sort);
            });
        }

        function updateSortIndicators() {
            const headers = table?.tHead?.rows[0]?.cells;
            if (!headers) {
                return;
            }

            Array.from(headers).forEach((header, column) => {
                if (!header.classList.contains("sortable-column")) {
                    return;
                }

                const active = state.sort?.column === column;
                header.setAttribute("aria-sort", active
                    ? state.sort.descending ? "descending" : "ascending"
                    : "none");
                const indicator = header.querySelector(".sort-indicator");
                if (indicator) {
                    indicator.textContent = active ? state.sort.descending ? "▼" : "▲" : "";
                }
            });
        }

        function savePaginationState() {
            const url = new URL(window.location.href);
            let savedStates = {};
            try {
                savedStates = JSON.parse(url.searchParams.get("__listPagination") || "{}");
            } catch {
                savedStates = {};
            }

            if (state.page === 0 && state.pageSize === initialPageSize) {
                delete savedStates[label];
            } else {
                savedStates[label] = { page: state.page, pageSize: state.pageSize };
            }

            const nextValue = Object.keys(savedStates).length > 0
                ? JSON.stringify(savedStates)
                : null;
            if (url.searchParams.get("__listPagination") === nextValue) {
                return;
            }

            if (nextValue) {
                url.searchParams.set("__listPagination", nextValue);
            } else {
                url.searchParams.delete("__listPagination");
            }

            window.history.replaceState(window.history.state, "", url);
            window.refreshNavigationReturnUrls?.();
        }

        function addPageButton(text, page, options) {
            const button = document.createElement("button");
            button.type = "button";
            button.className = `btn btn-sm ${options.active ? "btn-primary" : "btn-outline-secondary"}`;
            button.textContent = text;
            button.disabled = options.disabled;
            button.setAttribute("aria-label", options.label);
            if (options.active) {
                button.setAttribute("aria-current", "page");
            }
            button.addEventListener("click", () => {
                if (state.page === page) {
                    return;
                }

                state.page = page;
                state.render();
                window.scrollToPageTop();
            });
            pagination.append(button);
        }

        state.render = () => {
            const allRows = allItems();
            const items = allRows.filter(item => !state.search
                || item.textContent.toLocaleLowerCase().includes(state.search));
            const pageCount = Math.ceil(items.length / state.pageSize);
            state.page = Math.min(state.page, Math.max(pageCount - 1, 0));
            const start = state.page * state.pageSize;
            const end = Math.min(start + state.pageSize, items.length);

            allRows.forEach(item => {
                const index = items.indexOf(item);
                item.hidden = index < start || index >= end;
            });

            let emptyRow = table?.querySelector("[data-list-search-empty]");
            if (table && !emptyRow) {
                emptyRow = document.createElement("tr");
                emptyRow.dataset.listSearchEmpty = "true";
                emptyRow.dataset.paginationEmpty = "true";
                const emptyCell = document.createElement("td");
                emptyCell.colSpan = table.tHead?.rows[0]?.cells.length || 1;
                emptyCell.className = "text-center text-muted py-4";
                emptyCell.textContent = document.body.dataset.tableSearchEmpty || "No hay filas que coincidan con la búsqueda.";
                emptyRow.append(emptyCell);
                container.append(emptyRow);
            }
            if (emptyRow) {
                emptyRow.hidden = items.length > 0;
            }

            controls.hidden = allRows.length === 0;
            summary.textContent = items.length === 0
                ? document.body.dataset.tableNoResults || "Sin resultados"
                : (document.body.dataset.tableShowing || "Mostrando {0}-{1} de {2}")
                    .replace("{0}", String(start + 1))
                    .replace("{1}", String(end))
                    .replace("{2}", String(items.length));
            updateSortIndicators();

            pagination.replaceChildren();
            pagination.hidden = pageCount <= 1;
            if (items.length === 0) {
                savePaginationState();
                return;
            }
            if (pageCount <= 1) {
                savePaginationState();
                return;
            }

            addPageButton("«", 0, {
                disabled: state.page === 0,
                label: document.body.dataset.tableFirstPage || "Primera página"
            });
            addPageButton("‹", Math.max(state.page - 1, 0), {
                disabled: state.page === 0,
                label: document.body.dataset.tablePreviousPage || "Página anterior"
            });

            getPageItems(pageCount, state.page).forEach(page => {
                if (page === "ellipsis") {
                    const ellipsis = document.createElement("span");
                    ellipsis.className = "px-1 text-muted";
                    ellipsis.textContent = "…";
                    pagination.append(ellipsis);
                    return;
                }

                addPageButton(String(page + 1), page, {
                    active: page === state.page,
                    disabled: false,
                    label: (document.body.dataset.tablePageLabel || "Página {0}")
                        .replace("{0}", String(page + 1))
                });
            });

            addPageButton("›", Math.min(state.page + 1, pageCount - 1), {
                disabled: state.page >= pageCount - 1,
                label: document.body.dataset.tableNextPage || "Página siguiente"
            });
            addPageButton("»", pageCount - 1, {
                disabled: state.page >= pageCount - 1,
                label: document.body.dataset.tableLastPage || "Última página"
            });
            savePaginationState();
        };

        if (!fixedPageSize) {
            sizeSelect.addEventListener("change", () => {
                state.pageSize = Number(sizeSelect.value);
                state.page = 0;
                state.render();
                window.scrollToPageTop();
            });
        }

        searchInput.addEventListener("input", () => {
            state.search = searchInput.value.trim().toLocaleLowerCase();
            state.page = 0;
            state.render();
            saveListState("__listSearch", label, searchInput.value.trim(), searchInput.value.trim().length === 0);
        });

        setupSortableHeaders();
        applySort();
        paginationStates.set(container, state);
        state.render();
        return state;
    }

    document.querySelectorAll("[data-list-pagination]").forEach(initializeListPagination);
    window.refreshListPagination = container => {
        const state = initializeListPagination(container);
        state?.render();
    };
    window.showListPaginationItem = (container, item) => {
        const state = paginationStates.get(container);
        const index = getItems(container).indexOf(item);
        if (!state || index < 0) {
            return false;
        }

        state.page = Math.floor(index / state.pageSize);
        state.render();
        return true;
    };
})();
