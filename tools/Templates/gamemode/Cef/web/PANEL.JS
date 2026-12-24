const cef = window.GothicOnlineCef;
const texts = window.PanelTexts ?? {};
const ping = document.getElementById("ping");
const result = document.getElementById("result");
let number = 0;

document.documentElement.lang = texts.language ?? "";
document.title = texts.title ?? "";
ping.textContent = texts.ping ?? "";
ping.hidden = !ping.textContent.trim();
ping.disabled = !cef.connect();
ping.onclick = async () => {
    ping.disabled = true;
    try {
        const reply = await cef.request("panel.ping", { number: ++number });
        result.textContent = (texts.success ?? "").replace(/\{number\}/g, () => reply.number);
    } catch (error) {
        if (error.code !== "page_closed") result.textContent = texts.failure ?? "";
    } finally {
        ping.disabled = false;
    }
};
