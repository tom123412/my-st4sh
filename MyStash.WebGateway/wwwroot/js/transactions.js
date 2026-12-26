(() => {
    let restoringAccountFromHistory = false;

    const getAccountSelect = () => document.getElementById("account-select");
    const amountInput = document.getElementById("transaction-amount");
    const dateInput = document.getElementById("transaction-date");
    const transactionsList = document.getElementById("transactions-list");

    if (!amountInput || !dateInput || !transactionsList) return;

    amountInput.addEventListener("keydown", event => {
        if (event.key === "-") {
            event.preventDefault();
        }
    });

    amountInput.addEventListener("input", () => {
        const input = amountInput.value;
        if (input.includes("-")) {
            amountInput.value = "";
            return;
        }

        const digits = input.replace(/\D/g, "");
        if (digits.length === 0) {
            amountInput.value = "";
            return;
        }

        if (digits.length < 3) {
            amountInput.value = digits;
        } else {
            const whole = digits.slice(0, -2).replace(/^0+(?=\d)/, "") || "0";
            const cents = digits.slice(-2);
            amountInput.value = `${whole}.${cents}`;
        }

        amountInput.setSelectionRange(amountInput.value.length, amountInput.value.length);
    });

    const updateAccountUrl = (method = "pushState") => {
        const accountSelect = getAccountSelect();
        if (!accountSelect) return;

        const url = new URL(window.location.href);
        url.searchParams.set("accountId", accountSelect.value);
        window.history[method]({}, "", url);
    };

    // HTMX 4 colon-separated event names & ctx payload
    htmx.on("htmx:after:swap", event => {
        if (event.detail.ctx?.target?.id === "accounts-list") {
            updateAccountUrl("replaceState");
        }
    });

    htmx.on("htmx:after:request", event => {
        if (event.detail.ctx?.sourceElement?.id === "transaction-form") {
            amountInput.focus();
        }
    });

    new MutationObserver(() => {
        const highlightedRow = transactionsList.querySelector(".new-transaction-highlight");
        if (!highlightedRow) return;

        highlightedRow.scrollIntoView({
            behavior: "smooth",
            block: "nearest",
            inline: "nearest"
        });
    }).observe(transactionsList, { childList: true, subtree: true });

    document.addEventListener("change", event => {
        if (event.target.id === "account-select" && !restoringAccountFromHistory) {
            updateAccountUrl();
        }
    });

    const today = new Date();
    dateInput.value =
        `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, "0")}-${String(today.getDate()).padStart(2, "0")}`;

    window.addEventListener("popstate", () => {
        const accountSelect = getAccountSelect();
        if (!accountSelect) return;

        const accountId = new URL(window.location.href).searchParams.get("accountId");
        const optionExists = Array.from(accountSelect.options).some(option => option.value === accountId);
        accountSelect.value = optionExists ? accountId : accountSelect.options[0]?.value;
        restoringAccountFromHistory = true;
        accountSelect.dispatchEvent(new Event("change", { bubbles: true }));
        restoringAccountFromHistory = false;
        updateAccountUrl("replaceState");
    });
})();
