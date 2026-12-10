(() => {
    const form = document.getElementById("commercial-assistant-form");
    if (!form) return;

    const input = document.getElementById("assistant-question");
    const result = document.getElementById("assistant-result");
    const submit = form.querySelector('button[type="submit"]');
    const token = form.querySelector('input[name="__RequestVerificationToken"]').value;
    let isLoading = false;
    let contextoCotizacionId = null;
    let contextoCalculo = null;

    function createLink(url, label, initialMessage) {
        const element = document.createElement("a");
        element.className = "btn btn-sm btn-primary mt-3";
        element.href = url;
        element.textContent = label;
        if (initialMessage) {
            element.addEventListener("click", event => {
                event.preventDefault();
                const conversationForm = document.createElement("form");
                conversationForm.method = "post";
                conversationForm.action = form.dataset.prepareUrl;
                for (const [name, value] of [["__RequestVerificationToken", token], ["mensaje", initialMessage]]) {
                    const hidden = document.createElement("input");
                    hidden.type = "hidden";
                    hidden.name = name;
                    hidden.value = value;
                    conversationForm.append(hidden);
                }
                document.body.append(conversationForm);
                element.textContent = form.dataset.preparing;
                element.setAttribute("aria-disabled", "true");
                element.style.pointerEvents = "none";
                conversationForm.submit();
            });
        }
        result.append(element);
    }

    function createReplyChips() {
        const chips = document.createElement("div");
        chips.className = "d-flex flex-wrap gap-2 mt-3";
        const confirm = document.createElement("button");
        confirm.type = "button";
        confirm.className = "btn btn-sm btn-primary";
        confirm.textContent = form.dataset.confirm || "Sí, confirmo";
        confirm.addEventListener("click", () => {
            if (isLoading) return;
            input.value = "Sí";
            form.requestSubmit();
        });
        const correct = document.createElement("button");
        correct.type = "button";
        correct.className = "btn btn-sm btn-outline-secondary";
        correct.textContent = form.dataset.correct || "Corregir";
        correct.addEventListener("click", () => input.focus());
        chips.append(confirm, correct);
        result.append(chips);
    }

    function addThreadBubble(who, text, type = "") {
        result.hidden = false;
        const row = document.createElement("div");
        row.className = `assistant-thread-row ${who === "Tú" ? "is-user" : "is-assistant"} ${type}`;
        if (who !== "Tú") {
            const avatar = document.createElement("div");
            avatar.className = "assistant-thread-avatar";
            avatar.setAttribute("aria-hidden", "true");
            avatar.textContent = "IA";
            row.append(avatar);
        }
        const bubble = document.createElement("div");
        bubble.className = "assistant-thread-bubble";
        if (text) bubble.textContent = text;
        row.append(bubble);
        if (who === "Tú") {
            const avatar = document.createElement("div");
            avatar.className = "assistant-thread-avatar is-user";
            avatar.setAttribute("aria-hidden", "true");
            avatar.textContent = "Tú";
            row.append(avatar);
        }
        result.append(row);
        row.scrollIntoView({ block: "nearest" });
    }

    function setLoading(message) {
        result.hidden = false;
        result.className = "assistant-thread";
        if (!result.dataset.started) {
            document.querySelector(".assistant-welcome")?.setAttribute("hidden", "hidden");
            result.dataset.started = "true";
        }
        addThreadBubble("Tú", message);
        const loader = document.createElement("div");
        loader.className = "assistant-thread-row is-assistant";
        const avatar = document.createElement("div");
        avatar.className = "assistant-thread-avatar";
        avatar.setAttribute("aria-hidden", "true");
        avatar.textContent = "IA";
        const bubble = document.createElement("div");
        bubble.className = "assistant-thread-bubble assistant-loading";
        const dots = document.createElement("span");
        dots.textContent = "•••";
        const text = document.createElement("span");
        text.textContent = form.dataset.loading;
        bubble.append(dots, text);
        loader.append(avatar, bubble);
        loader.dataset.loading = "true";
        result.append(loader);
    }

    function setAnswer(message) {
        result.hidden = false;
        result.querySelector("[data-loading='true']")?.remove();
        addThreadBubble("Asistente", message);
    }

    function setError(message) {
        result.hidden = false;
        result.querySelector("[data-loading='true']")?.remove();
        addThreadBubble("Asistente", message, "is-error");
    }

    document.querySelectorAll(".assistant-suggestion").forEach(button => {
        button.addEventListener("click", () => {
            if (isLoading) return;
            input.value = button.dataset.prompt || "";
            input.focus();
            submit.disabled = false;
        });
    });

    document.querySelectorAll(".assistant-history-item").forEach(button => {
        button.addEventListener("click", () => {
            if (isLoading) return;
            input.value = button.dataset.prompt || "";
            input.focus();
            submit.disabled = false;
        });
    });

    document.getElementById("assistant-new-chat")?.addEventListener("click", () => {
        if (isLoading) return;
        result.replaceChildren();
        result.hidden = true;
        delete result.dataset.started;
        contextoCotizacionId = null;
        contextoCalculo = null;
        document.querySelector(".assistant-welcome")?.removeAttribute("hidden");
        input.value = "";
        input.style.height = "auto";
        submit.disabled = true;
        input.focus();
    });

    input.addEventListener("input", () => {
        submit.disabled = !input.value.trim();
    });
    input.addEventListener("keydown", event => {
        if (event.key === "Enter" && !event.shiftKey) {
            event.preventDefault();
            if (input.value.trim()) form.requestSubmit(submit);
        }
    });
    input.addEventListener("input", () => {
        input.style.height = "auto";
        input.style.height = `${Math.min(input.scrollHeight, 128)}px`;
    });
    submit.disabled = !input.value.trim();

    form.addEventListener("submit", async event => {
        event.preventDefault();
        const message = input.value.trim();
        if (!message || isLoading) return;

        isLoading = true;
        setLoading(message);
        input.value = "";
        input.style.height = "auto";
        submit.disabled = true;
        input.disabled = true;

        try {
            const response = await fetch(form.action, {
                method: "POST",
                headers: { "Content-Type": "application/json", "RequestVerificationToken": token },
                body: JSON.stringify({ mensaje: message, contextoCotizacionId, contextoCalculo })
            });
            if (!response.ok) throw new Error(await response.text() || form.dataset.unavailable);

            const answer = await response.json();
            setAnswer(answer.mensaje);
            contextoCalculo = answer.tipo === "calculo_riego" ? answer.contextoCalculo : null;
            if (contextoCalculo?.propuesta && !contextoCalculo.propuesta.confirmada) createReplyChips();

            if (answer.tipo !== "buscar_cotizacion") {
                contextoCotizacionId = null;
            }
            if (answer.tipo === "cotizacion") {
                createLink(form.dataset.quoteUrl, form.dataset.startQuote, message);
            }
            if (answer.tipo === "buscar_cotizacion") {
                contextoCotizacionId = Number.isInteger(answer.contextoCotizacionId)
                    ? answer.contextoCotizacionId : null;
                if (answer.cotizaciones?.length) {
                    const list = document.createElement("ul");
                    list.className = "assistant-price-list";
                    answer.cotizaciones.forEach(item => {
                        const row = document.createElement("li");
                        const link = document.createElement("a");
                        link.href = item.url;
                        link.textContent = item.folio;
                        const details = document.createElement("span");
                        details.textContent = `${item.cliente} — ${item.fechaCotizacion?.slice(0, 10)} — ${item.total} ${item.moneda}`;
                        row.append(link, details);
                        list.append(row);
                    });
                    result.append(list);
                }
                createLink(form.dataset.quotesUrl, form.dataset.showQuotes);
            }
            if (answer.tipo === "precio" && answer.productos?.length) {
                const list = document.createElement("ul");
                list.className = "assistant-price-list";
                const formatter = new Intl.NumberFormat(document.documentElement.lang || "es-MX", {
                    style: "currency", currency: "USD"
                });
                answer.productos.forEach(item => {
                    const row = document.createElement("li");
                    const sku = document.createElement("strong");
                    sku.textContent = item.sku;
                    const description = document.createElement("span");
                    description.textContent = item.descripcion;
                    const price = document.createElement("b");
                    price.textContent = `${formatter.format(item.precioLista)} / ${item.unidad}`;
                    row.append(sku, description, price);
                    list.append(row);
                });
                result.append(list);
                if (answer.hayMas) {
                    const more = document.createElement("p");
                    more.className = "small text-secondary mb-0";
                    more.textContent = form.dataset.more;
                    result.append(more);
                }
            }
        } catch (error) {
            setError(error.message || form.dataset.unavailable);
        } finally {
            isLoading = false;
            submit.disabled = !input.value.trim();
            input.disabled = false;
            input.focus();
        }
    });
})();
