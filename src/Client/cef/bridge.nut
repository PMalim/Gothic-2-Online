// Load after the --cef version of protocol.g.nut. A game mode owns the Browser instance.
CSharpCef <- {
    browser = null,
    ready = false,
    pending = [],
    function attach(browser) {
        if (this.browser != null && this.browser != browser) {
            closePage();
            pending.clear();
        }
        this.browser = browser;
        ready = false;
        if (browser == null) pending.clear();
    },
    function closePage() {
        if (!ready || browser == null) return;
        g2oCefClose();
        try { browser.call("g2oCefClosed"); } catch (error) {}
    },
    function deliver(message) {
        try { browser.call("g2oCefReceive", message.name, message.json); }
        catch (error) { print("[C# CEF] Page callback failed: " + error); }
    }
};

function g2oCefReady() {
    if (CSharpCef.browser == null) return;
    CSharpCef.ready = true;
    local pending = CSharpCef.pending;
    CSharpCef.pending = [];
    foreach (message in pending) CSharpCef.deliver(message);
    CSharpProtocol.send(CSharpCefClientMessage("@ready", "{}"));
}

function g2oCefSend(name, json) {
    if (!CSharpCef.ready || typeof name != "string" || typeof json != "string"
        || name.len() == 0 || name.len() > 64 || json.len() == 0 || json.len() > 16384) return;
    for (local i = 0; i < name.len(); i++) {
        local c = name[i];
        if (!((c >= 65 && c <= 90) || (c >= 97 && c <= 122) || (c >= 48 && c <= 57)
            || c == 46 || c == 95 || c == 45 || c == 58)) return;
    }
    CSharpProtocol.send(CSharpCefClientMessage(name, json));
}

function g2oCefRequest(json) {
    if (CSharpCef.ready && typeof json == "string" && json.len() > 0 && json.len() <= 16384)
        CSharpProtocol.send(CSharpCefClientMessage("@request", json));
}

function g2oCefCancel(json) {
    if (CSharpCef.ready && typeof json == "string" && json.len() > 0 && json.len() <= 66)
        CSharpProtocol.send(CSharpCefClientMessage("@cancel", json));
}

function g2oCefClose() {
    if (CSharpCef.ready) CSharpProtocol.send(CSharpCefClientMessage("@close", "{}"));
}

CSharpProtocol.on(CSharpCefServerMessage, function(message) {
    if (CSharpCef.ready && CSharpCef.browser != null) {
        CSharpCef.deliver(message);
        return;
    }
    if (message.name == "@response") return;
    // Keep a bounded queue until the page installs its JavaScript receiver.
    if (CSharpCef.pending.len() >= 32) CSharpCef.pending.remove(0);
    CSharpCef.pending.append(message);
});
