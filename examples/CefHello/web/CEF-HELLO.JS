(() => {
    "use strict";
    const cef = window.GothicOnlineCef;
    const texts = window.CefHelloTexts ?? {};
    const status = document.getElementById("status");
    const response = document.getElementById("response");
    const ping = document.getElementById("ping");
    let number = 0;

    document.documentElement.lang = texts.language ?? "";
    document.title = texts.title ?? "";
    document.getElementById("heading").textContent = texts.heading ?? "";
    document.getElementById("hint").textContent = texts.hint ?? "";
    status.textContent = texts.connecting ?? "";
    ping.textContent = texts.pingButton ?? "";
    ping.hidden = !ping.textContent.trim();

    cef.on("demo.ready", payload => {
        status.textContent = (texts.connected ?? "").replace(/\{player\}/g, () => payload.player);
        ping.disabled = false;
    });
    ping.addEventListener("click", async () => {
        ping.disabled = true;
        try {
            const payload = await cef.request("demo.ping", { number: ++number });
            response.textContent = (texts.pong ?? "").replace(/\{number\}/g, () => payload.number);
        } catch (error) {
            if (error.code !== "page_closed") response.textContent = texts.pongFailed ?? "";
        } finally {
            ping.disabled = false;
        }
    });
    if (!cef.connect()) status.textContent = texts.disconnected ?? "";
})();
