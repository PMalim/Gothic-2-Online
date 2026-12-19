(() => {
    "use strict";

    const listeners = new Map();
    const pending = new Map();
    const validName = /^[A-Za-z0-9._:-]{1,64}$/;
    const pageId = Date.now().toString(36) + "-" + Math.random().toString(36).slice(2);
    let sequence = 0;
    let connected = false;

    function encode(payload) {
        const json = JSON.stringify(payload);
        if (json === undefined) throw new TypeError("Expected a JSON payload.");
        // Escape UTF-16 code units to keep the wire text ASCII in both supported G2O code pages.
        const wire = json.replace(/[\u007f-\uffff]/g, ch => "\\u" + ch.charCodeAt(0).toString(16).padStart(4, "0"));
        if (wire.length > 16384) throw new RangeError("CEF JSON exceeds 16384 bytes.");
        return wire;
    }

    function requestError(code) {
        return Object.assign(new Error(code), { code });
    }

    window.g2oCefReceive = (name, json) => {
        const handlers = listeners.get(name);
        if (!handlers && name !== "@response") return;
        let payload;
        try { payload = JSON.parse(json); }
        catch (error) { console.error("[C# CEF] Invalid JSON.", error); return; }
        if (name === "@response") {
            const request = pending.get(payload?.id);
            if (request) request.finish(payload.error ?? null, payload.value);
            return;
        }
        for (const handler of [...handlers]) {
            try { handler(payload); }
            catch (error) { console.error("[C# CEF] Event handler failed.", error); }
        }
    };

    window.g2oCefClosed = () => {
        for (const request of pending.values()) request.finish("page_closed");
    };
    window.addEventListener?.("pagehide", () => {
        if (connected) window.squirrel.call("g2oCefClose");
        window.g2oCefClosed();
        connected = false;
    });

    window.GothicOnlineCef = Object.freeze({
        on(name, handler) {
            if (typeof name !== "string" || !validName.test(name) || typeof handler !== "function")
                throw new TypeError("Expected a CEF event name and handler.");
            let handlers = listeners.get(name);
            if (!handlers) listeners.set(name, handlers = new Set());
            handlers.add(handler);
            return () => handlers.delete(handler);
        },
        connect() {
            if (connected) return true;
            if (typeof window.squirrel?.call !== "function") return false;
            window.squirrel.call("g2oCefReady");
            connected = true;
            return true;
        },
        send(name, payload) {
            if (!connected) return false;
            if (typeof name !== "string" || !validName.test(name)) throw new TypeError("Invalid CEF event name.");
            window.squirrel.call("g2oCefSend", name, encode(payload));
            return true;
        },
        request(name, payload, { timeoutMs = 5000, signal } = {}) {
            return new Promise((resolve, reject) => {
                if (!connected) throw requestError("not_connected");
                if (typeof name !== "string" || !validName.test(name)) throw new TypeError("Invalid CEF request name.");
                if (!Number.isInteger(timeoutMs) || timeoutMs < 1 || timeoutMs > 30000)
                    throw new RangeError("Expected a timeout between 1 and 30000 ms.");
                if (signal?.aborted) throw requestError("cancelled");
                if (pending.size >= 16) throw requestError("busy");
                if (payload === undefined) throw new TypeError("Expected a JSON payload.");

                const id = pageId + "-" + (++sequence).toString(36);
                const wire = encode({ id, name, payload });
                function finish(error, value) {
                    if (!pending.delete(id)) return;
                    clearTimeout(timer);
                    signal?.removeEventListener("abort", abort);
                    if (error === null) resolve(value);
                    else reject(error instanceof Error ? error : requestError(error));
                }
                function cancel(code) {
                    finish(code);
                    try { window.squirrel.call("g2oCefCancel", encode(id)); } catch {}
                }
                function abort() { cancel("cancelled"); }
                const timer = setTimeout(() => cancel("timeout"), timeoutMs);
                pending.set(id, { finish });
                signal?.addEventListener("abort", abort, { once: true });
                try { window.squirrel.call("g2oCefRequest", wire); }
                catch (error) { finish(error); }
            });
        }
    });
})();
