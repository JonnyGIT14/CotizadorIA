(() => {
    const form = document.getElementById("commercial-assistant-form");
    const input = document.getElementById("assistant-question");
    const result = document.getElementById("assistant-result");
    const submit = form.querySelector('button[type="submit"]');
    const token = form.querySelector('input[name="__RequestVerificationToken"]').value;

    document.getElementById("assistant-price-example").addEventListener("click", event => {
        input.placeholder = event.currentTarget.dataset.prompt;
        input.focus();
    });

    function link(url, label) {
        const element = document.createElement("a");
        element.className = "btn btn-sm btn-outline-primary mt-2";
        element.href = url;
        element.textContent = label;
        result.append(element);
    }

    form.addEventListener("submit", async event => {
        event.preventDefault();
        const message = input.value.trim();
        if (!message) return;
        result.replaceChildren();
        result.hidden = false;
        result.textContent = form.dataset.loading;
        submit.disabled = true;
        try {
            const response = await fetch(form.action, {
                method: "POST",
                headers: { "Content-Type": "application/json", "RequestVerificationToken": token },
                body: JSON.stringify({ mensaje: message })
            });
            if (!response.ok) {
                throw new Error(await response.text() || form.dataset.unavailable);
            }
            const answer = await response.json();
            result.textContent = answer.mensaje;
            if (answer.tipo === "cotizacion") link(form.dataset.quoteUrl, form.dataset.startQuote);
            if (answer.tipo === "buscar_cotizacion") link(form.dataset.quotesUrl, form.dataset.showQuotes);
            if (answer.tipo === "precio" && answer.productos?.length) {
                const list = document.createElement("ul");
                list.className = "mt-2 mb-1";
                const formatter = new Intl.NumberFormat(document.documentElement.lang || "es-MX", {
                    style: "currency", currency: "USD"
                });
                answer.productos.forEach(item => {
                    const row = document.createElement("li");
                    row.textContent = `${item.sku} — ${item.descripcion}: ${formatter.format(item.precioLista)} / ${item.unidad}`;
                    list.append(row);
                });
                result.append(list);
                if (answer.hayMas) {
                    const more = document.createElement("p");
                    more.className = "small text-secondary";
                    more.textContent = form.dataset.more;
                    result.append(more);
                }
            }
        } catch (error) {
            result.textContent = error.message || form.dataset.unavailable;
        } finally {
            submit.disabled = false;
        }
    });
})();
