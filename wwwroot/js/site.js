// Please see documentation at https://learn.microsoft.com/aspnet/core/client-side/bundling-and-minification
// for details on configuring this project to bundle and minify static web assets.

// Write your JavaScript code.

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

    function initializeListPagination(container) {
        if (paginationStates.has(container)) {
            return paginationStates.get(container);
        }

        if (getItems(container).length === 0) {
            return null;
        }

        const label = container.dataset.paginationLabel || "elementos";
        const controls = document.createElement("div");
        controls.className = "list-pagination-controls d-flex flex-column flex-sm-row justify-content-between align-items-sm-center gap-2 my-2";

        const sizeLabel = document.createElement("label");
        sizeLabel.className = "d-flex align-items-center gap-2 small mb-0";
        const sizeLabelText = document.createElement("span");
        sizeLabelText.textContent = "Mostrar";

        const sizeSelect = document.createElement("select");
        sizeSelect.className = "form-select form-select-sm w-auto";
        sizeSelect.setAttribute("aria-label", `Elementos de ${label} por página`);
        pageSizes.forEach(size => {
            const option = document.createElement("option");
            option.value = String(size);
            option.textContent = String(size);
            option.selected = size === 10;
            sizeSelect.append(option);
        });

        const sizeSuffix = document.createElement("span");
        sizeSuffix.textContent = "por página";
        sizeLabel.append(sizeLabelText, sizeSelect, sizeSuffix);

        const summary = document.createElement("span");
        summary.className = "small text-muted";
        summary.setAttribute("aria-live", "polite");

        const pagination = document.createElement("nav");
        pagination.setAttribute("aria-label", `Paginación de ${label}`);
        pagination.className = "d-flex align-items-center gap-1";

        const table = container.closest("table");
        const insertionPoint = table ? table.parentElement : container;
        insertionPoint.insertAdjacentElement("afterend", controls);
        controls.append(sizeLabel, summary, pagination);

        const state = {
            page: 0,
            pageSize: 10,
            render: null
        };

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
            const items = getItems(container);
            const pageCount = Math.ceil(items.length / state.pageSize);
            state.page = Math.min(state.page, Math.max(pageCount - 1, 0));
            const start = state.page * state.pageSize;
            const end = Math.min(start + state.pageSize, items.length);

            items.forEach((item, index) => {
                item.hidden = index < start || index >= end;
            });

            controls.hidden = items.length === 0;
            summary.textContent = items.length === 0
                ? "0 elementos"
                : `Mostrando ${start + 1}-${end} de ${items.length}`;

            pagination.replaceChildren();
            pagination.hidden = pageCount <= 1;
            if (pageCount <= 1) {
                return;
            }

            addPageButton("«", 0, {
                disabled: state.page === 0,
                label: "Primera página"
            });
            addPageButton("‹", Math.max(state.page - 1, 0), {
                disabled: state.page === 0,
                label: "Página anterior"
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
                    label: `Página ${page + 1}`
                });
            });

            addPageButton("›", Math.min(state.page + 1, pageCount - 1), {
                disabled: state.page >= pageCount - 1,
                label: "Página siguiente"
            });
            addPageButton("»", pageCount - 1, {
                disabled: state.page >= pageCount - 1,
                label: "Última página"
            });
        };

        sizeSelect.addEventListener("change", () => {
            state.pageSize = Number(sizeSelect.value);
            state.page = 0;
            state.render();
            window.scrollToPageTop();
        });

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
