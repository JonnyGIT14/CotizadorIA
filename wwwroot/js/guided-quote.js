(() => {
    const form = document.getElementById("guided-quote-form");
    const conversation = document.getElementById("guided-conversation");
    const message = document.getElementById("guided-message");
    const send = document.getElementById("guided-send");
    const preview = document.getElementById("guided-preview");
    const error = document.getElementById("guided-message-error");
    const client = form.querySelector("#ClienteId");
    const crop = form.querySelector("#CultivoId");
    const product = document.getElementById("guided-product");
    const lines = document.getElementById("guided-lines");
    const token = form.querySelector('input[name="__RequestVerificationToken"]').value;
    let pending = "general";
    let hasProblem = false;
    let discountAnswered = form.dataset.editing === "true";
    let ivaAnswered = discountAnswered;
    let notesAnswered = discountAnswered;

    form.noValidate = true;

    function say(who, text) {
        const row = document.createElement("div");
        const isUser = who === form.dataset.you;
        row.className = `assistant-chat-row ${isUser ? "assistant-chat-row-user" : "assistant-chat-row-assistant"}`;
        const avatar = document.createElement("div");
        avatar.className = "assistant-chat-avatar";
        avatar.setAttribute("aria-hidden", "true");
        avatar.textContent = isUser ? "Tú" : "IA";
        const bubble = document.createElement("p");
        bubble.className = "assistant-chat-bubble";
        const name = document.createElement("strong");
        name.textContent = who;
        const content = document.createElement("span");
        content.textContent = text;
        bubble.append(name, content);
        row.append(isUser ? bubble : avatar, isUser ? avatar : bubble);
        conversation.append(row);
        row.scrollIntoView({ block: "nearest" });
    }

    function normalize(value) {
        return (value || "").trim().normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLocaleLowerCase();
    }

    function updateGuidedUI() {
        const summaryItems = [
            ["cliente", client.value ? client.selectedOptions[0].textContent.trim() : null],
            ["productos", lines.querySelector(".guided-line") ? `${lines.querySelectorAll(".guided-line").length}` : null],
            ["cultivo", crop.value ? crop.selectedOptions[0].textContent.trim() : null],
            ["vigencia", form.querySelector("#FechaVigencia").value || null],
            ["tipoCambio", form.querySelector("#TipoCambio").value || null]
        ];
        summaryItems.forEach(([key, value]) => {
            const item = document.querySelector(`[data-summary="${key}"]`);
            if (item) item.querySelector("dd").textContent = value || form.dataset.pending;
        });

        const completed = summaryItems.filter(([, value]) => value).length;
        const count = document.getElementById("guided-summary-count");
        if (count) count.textContent = `${completed}/5`;

        const question = nextQuestion()[0];
        document.querySelectorAll("[data-progress-step]").forEach(step => {
            const stepName = step.dataset.progressStep;
            const reached = question === stepName;
            step.classList.toggle("is-active", reached);
            step.classList.toggle("is-complete",
                (stepName === "cliente" && client.value)
                || (stepName === "productos" && lines.querySelector(".guided-line"))
                || (stepName === "cultivo" && crop.value)
                || (stepName === "general" && question === "general"));
        });
    }

    function findOption(select, value, problems) {
        const term = normalize(value);
        if (!term || term.length > 200) {
            problems.push(form.dataset.invalid);
            return null;
        }
        const options = Array.from(select.options).filter(option => option.value);
        const exact = options.filter(option =>
            normalize(option.dataset.code) === term || normalize(option.dataset.name) === term);
        const matches = exact.length ? exact : options.filter(option =>
            normalize(option.dataset.code).includes(term) || normalize(option.dataset.name).includes(term));
        if (matches.length === 1) return matches[0];
        if (matches.length === 0) problems.push(`${form.dataset.notFound} "${value}".`);
        else problems.push(`${form.dataset.ambiguous} ${matches.slice(0, 5).map(x => x.textContent.trim()).join("; ")}.`);
        return null;
    }

    function renumber() {
        lines.querySelectorAll(".guided-line").forEach((line, index) => {
            line.querySelectorAll("input").forEach(input => {
                input.name = input.name.replace(/Lineas\[\d+\]/, `Lineas[${index}]`);
            });
        });
    }

    function setProduct(item, problems) {
        if (!item || typeof item.busqueda !== "string") {
            problems.push(form.dataset.invalid);
            return false;
        }
        const option = findOption(product, item.busqueda, problems);
        if (!option) return false;
        const action = item.accion || "agregar";
        const existing = Array.from(lines.querySelectorAll(".guided-line")).find(line =>
            line.querySelector('input[name$=".ProductoId"]').value === option.value);
        if (action === "quitar") {
            if (!existing) {
                problems.push(`${form.dataset.notFound} "${item.busqueda}".`);
                return false;
            }
            existing.remove();
            renumber();
            return true;
        }
        if (!["agregar", "reemplazar"].includes(action) || typeof item.cantidad !== "number"
            || !Number.isFinite(item.cantidad) || item.cantidad < 0.001 || item.cantidad > 999999999
            || Math.abs(item.cantidad * 1000 - Math.round(item.cantidad * 1000)) > 0.000001) {
            problems.push(`${form.dataset.quantity} ${option.textContent.trim()}.`);
            return false;
        }
        const quantity = existing && action === "agregar"
            ? Number(existing.querySelector('input[name$=".Cantidad"]').value) + item.cantidad
            : item.cantidad;
        if (quantity > 999999999) {
            problems.push(`${form.dataset.quantity} ${option.textContent.trim()}.`);
            return false;
        }
        if (existing) existing.remove();
        const index = lines.querySelectorAll(".guided-line").length;
        const line = document.createElement("div");
        line.className = "guided-line";
        const label = document.createElement("span");
        label.textContent = `${option.textContent.trim()} · ${quantity}`;
        const productInput = document.createElement("input");
        productInput.type = "hidden";
        productInput.name = `Lineas[${index}].ProductoId`;
        productInput.value = option.value;
        const quantityInput = document.createElement("input");
        quantityInput.type = "hidden";
        quantityInput.name = `Lineas[${index}].Cantidad`;
        quantityInput.value = String(quantity);
        line.append(label, productInput, quantityInput);
        lines.append(line);
        renumber();
        return true;
    }

    function nextQuestion() {
        if (!client.value) return ["cliente", form.dataset.clientQuestion];
        if (!lines.querySelector(".guided-line")) return ["productos", form.dataset.productsQuestion];
        if (!crop.value) return ["cultivo", form.dataset.cropQuestion];
        if (!form.querySelector("#FechaVigencia").value) return ["vigencia", form.dataset.validityQuestion];
        if (!form.querySelector("#TipoCambio").value) return ["tipoCambio", form.dataset.exchangeQuestion];
        if (!discountAnswered) return ["descuento", form.dataset.discountQuestion];
        if (!ivaAnswered) return ["iva", form.dataset.ivaQuestion];
        if (!notesAnswered) return ["observaciones", form.dataset.notesQuestion];
        return ["general", form.dataset.ready];
    }

    function applyAnswer(data) {
        const problems = [];
        let problemField = null;
        let changed = false;
        for (const [field, select] of [["cliente", client], ["cultivo", crop]]) {
            if (data[field] != null) {
                const option = typeof data[field] === "string" ? findOption(select, data[field], problems) : null;
                if (option) { select.value = option.value; changed = true; }
                else {
                    if (typeof data[field] !== "string") problems.push(form.dataset.invalid);
                    problemField ||= field;
                }
            }
        }
        if (data.productos != null) {
            if (!Array.isArray(data.productos) || data.productos.length > 30) {
                problems.push(form.dataset.invalid);
                problemField ||= "productos";
            } else data.productos.forEach(item => {
                if (setProduct(item, problems)) changed = true;
                else problemField ||= "productos";
            });
        }
        for (const [field, id, question] of [
            ["fechaCotizacion", "FechaCotizacion", "general"], ["fechaVigencia", "FechaVigencia", "vigencia"],
            ["tipoCambio", "TipoCambio", "tipoCambio"], ["descuento", "PorcentajeDescuento", "descuento"]
        ]) {
            if (data[field] != null) {
                const input = form.querySelector(`#${id}`);
                const previous = input.value;
                input.value = String(data[field]);
                if (!input.value || !input.checkValidity()) {
                    input.value = previous;
                    problems.push(form.dataset.invalid);
                    problemField ||= question;
                } else {
                    if (field === "descuento") discountAnswered = true;
                    changed = true;
                }
            }
        }
        for (const [field, id] of [["aplicarIva", "AplicarIva"], ["proyectoGrowSphere", "ProyectoGrowSphere"]]) {
            if (data[field] != null) {
                if (typeof data[field] !== "boolean") {
                    problems.push(form.dataset.invalid);
                    problemField ||= field === "aplicarIva" ? "iva" : "general";
                } else {
                    form.querySelector(`#${id}`).checked = data[field];
                    if (field === "aplicarIva") ivaAnswered = true;
                    changed = true;
                }
            }
        }
        if (data.observaciones != null) {
            if (typeof data.observaciones !== "string" || data.observaciones.length > 4000) {
                problems.push(form.dataset.invalid);
                problemField ||= "observaciones";
            } else {
                form.querySelector("#Observaciones").value = data.observaciones;
                notesAnswered = true;
                changed = true;
            }
        }
        hasProblem = problems.length > 0;
        if (changed) {
            const details = [];
            if (client.value) details.push(`${form.dataset.clientLabel}: ${client.selectedOptions[0].textContent.trim()}`);
            if (lines.querySelector(".guided-line")) {
                details.push(`${form.dataset.productsLabel}: ${Array.from(lines.querySelectorAll(".guided-line span")).map(x => x.textContent).join("; ")}`);
            }
            if (crop.value) details.push(`${form.dataset.cropLabel}: ${crop.selectedOptions[0].textContent.trim()}`);
            if (form.querySelector("#FechaVigencia").value) details.push(`${form.dataset.validityLabel}: ${form.querySelector("#FechaVigencia").value}`);
            if (form.querySelector("#TipoCambio").value) details.push(`${form.dataset.exchangeLabel}: ${form.querySelector("#TipoCambio").value}`);
            if (discountAnswered) details.push(`${form.dataset.discountLabel}: ${form.querySelector("#PorcentajeDescuento").value}%`);
            if (ivaAnswered) details.push(`IVA: ${form.querySelector("#AplicarIva").checked ? form.dataset.yes : form.dataset.no}`);
            if (notesAnswered && form.querySelector("#Observaciones").value) details.push(`${form.dataset.notesLabel}: ${form.querySelector("#Observaciones").value}`);
            say(form.dataset.assistant, details.join(" | "));
        }
        if (hasProblem) say(form.dataset.assistant, problems.join(" "));
        else if (!changed) say(form.dataset.assistant, form.dataset.noChanges);
        const question = nextQuestion();
        pending = problemField || question[0];
        if (!hasProblem) say(form.dataset.assistant, question[1]);
        updateGuidedUI();
    }

    async function sendMessage() {
        const text = message.value.trim();
        if (!text || send.disabled) return;
        say(form.dataset.you, text);
        message.value = "";
        error.hidden = true;
        send.disabled = true;
        preview.disabled = true;
        send.innerHTML = `<span class="spinner-border spinner-border-sm me-1" aria-hidden="true"></span>${form.dataset.loading}`;
        message.disabled = true;
        try {
            const response = await fetch(form.dataset.interpretUrl, {
                method: "POST",
                headers: { "Content-Type": "application/json", "RequestVerificationToken": token },
                body: JSON.stringify({ mensaje: text, campoPendiente: pending })
            });
            if (!response.ok) throw new Error(await response.text() || form.dataset.unavailable);
            applyAnswer(await response.json());
        } catch (exception) {
            hasProblem = true;
            message.value = text;
            error.textContent = exception.message || form.dataset.unavailable;
            error.hidden = false;
        } finally {
            send.disabled = false;
            send.textContent = form.dataset.send;
            message.disabled = false;
            preview.disabled = false;
            message.focus();
        }
    }

    document.querySelectorAll(".guided-suggestions button").forEach(button => {
        button.addEventListener("click", () => {
            message.value = button.dataset.prompt || "";
            message.focus();
        });
    });

    send.addEventListener("click", sendMessage);
    message.addEventListener("keydown", event => {
        if (event.key === "Enter") { event.preventDefault(); sendMessage(); }
    });
    form.addEventListener("submit", event => {
        const question = nextQuestion();
        if (hasProblem || question[0] !== "general") {
            event.preventDefault();
            pending = question[0];
            say(form.dataset.assistant, hasProblem ? form.dataset.invalid : question[1]);
            message.focus();
        }
    });
    if (form.dataset.initialMessage) {
        message.value = form.dataset.initialMessage;
        sendMessage();
    } else {
        pending = nextQuestion()[0];
    }
})();
