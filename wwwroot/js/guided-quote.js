(() => {
    const form = document.getElementById("guided-quote-form");
    const steps = Array.from(form.querySelectorAll("[data-step]"));
    const back = document.getElementById("guided-back");
    const next = document.getElementById("guided-next");
    const preview = document.getElementById("guided-preview");
    const lines = document.getElementById("guided-lines");
    const product = document.getElementById("guided-product");
    const productSearch = document.getElementById("guided-product-search");
    const quantity = document.getElementById("guided-quantity");
    const error = document.getElementById("guided-product-error");
    let current = 0;

    productSearch.addEventListener("input", () => {
        const search = productSearch.value.trim().toLocaleLowerCase();
        Array.from(product.options).forEach(option => {
            option.hidden = Boolean(option.value) && !option.textContent.toLocaleLowerCase().includes(search);
        });
        if (product.selectedOptions[0]?.hidden) product.value = "";
    });

    function showStep() {
        steps.forEach((step, index) => { step.hidden = index !== current; });
        document.querySelectorAll("[data-progress-step]").forEach((step, index) => {
            step.classList.toggle("is-active", index === current);
            step.classList.toggle("is-complete", index < current);
        });
        back.hidden = current === 0;
        next.hidden = current === steps.length - 1;
        preview.hidden = current !== steps.length - 1;
    }

    function renumber() {
        lines.querySelectorAll(".guided-line").forEach((line, index) => {
            line.querySelectorAll("input").forEach(input => {
                input.name = input.name.replace(/Lineas\[\d+\]/, `Lineas[${index}]`);
            });
        });
    }

    document.getElementById("guided-add").addEventListener("click", () => {
        if (!product.value || !quantity.checkValidity() || !quantity.value) {
            error.textContent = error.dataset.invalidMessage || error.textContent;
            error.hidden = false;
            return;
        }
        error.hidden = true;
        const index = lines.querySelectorAll(".guided-line").length;
        const line = document.createElement("div");
        line.className = "guided-line d-flex justify-content-between align-items-center gap-2 border-bottom py-2";
        const label = document.createElement("span");
        label.textContent = product.selectedOptions[0].textContent;
        const productInput = document.createElement("input");
        productInput.type = "hidden";
        productInput.name = `Lineas[${index}].ProductoId`;
        productInput.value = product.value;
        const quantityInput = document.createElement("input");
        quantityInput.type = "number";
        quantityInput.className = "form-control form-control-sm";
        quantityInput.style.maxWidth = "9rem";
        quantityInput.min = "0.001";
        quantityInput.max = "999999999";
        quantityInput.step = "0.001";
        quantityInput.required = true;
        quantityInput.setAttribute("aria-label", quantity.labels[0]?.textContent || "");
        quantityInput.name = `Lineas[${index}].Cantidad`;
        quantityInput.value = quantity.value;
        const remove = document.createElement("button");
        remove.type = "button";
        remove.className = "btn btn-sm btn-outline-secondary";
        remove.dataset.remove = "";
        remove.textContent = lines.dataset.removeLabel;
        line.append(label, productInput, quantityInput, remove);
        lines.append(line);
    });

    lines.addEventListener("click", event => {
        const button = event.target.closest("[data-remove]");
        if (button) {
            button.closest(".guided-line").remove();
            renumber();
        }
    });

    function validateStep() {
        if (current === 1 && !lines.querySelector(".guided-line")) {
            error.textContent = lines.dataset.requiredMessage;
            error.hidden = false;
            return false;
        }
        error.hidden = true;
        for (const input of steps[current].querySelectorAll("input, select, textarea")) {
            if (!input.reportValidity()) return false;
        }
        return true;
    }

    back.addEventListener("click", () => { current--; showStep(); });
    next.addEventListener("click", () => {
        if (validateStep()) { current++; showStep(); }
    });
    form.addEventListener("submit", event => {
        if (!validateStep()) event.preventDefault();
    });
    showStep();
})();
