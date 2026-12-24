const assert = require("node:assert/strict");
const { readFileSync } = require("node:fs");
const path = require("node:path");
const test = require("node:test");
const vm = require("node:vm");

const script = readFileSync(path.join(__dirname, "../src/Client/cef/CSHARP-CEF.JS"), "utf8");
const demoDirectory = path.join(__dirname, "../examples/CefHello/web");
const demoScript = readFileSync(path.join(demoDirectory, "CEF-HELLO.JS"), "utf8");
const demoTexts = readFileSync(path.join(demoDirectory, "CEF-HELLO-TEXTS.JS"), "utf8");

test("the browser sends ASCII JSON and restores Unicode when receiving it", () => {
    const calls = [];
    const window = { squirrel: { call: (...args) => calls.push(args) } };
    vm.runInNewContext(script, { window, console });
    const bridge = window.GothicOnlineCef;
    assert.equal(bridge.connect(), true);
    assert.equal(bridge.connect(), true);
    const text = "Caf\u00e9 \u{1f600}";
    bridge.send("test.echo", { text });
    assert.deepEqual(calls[0], ["g2oCefReady"]);
    assert.equal(calls.length, 2);
    assert.deepEqual(calls[1].slice(0, 2), ["g2oCefSend", "test.echo"]);
    assert.match(calls[1][2], /^[\u0000-\u007f]+$/u);
    assert.equal(JSON.parse(calls[1][2]).text, text);

    const received = [];
    const off = bridge.on("test.reply", payload => received.push(payload.text));
    window.g2oCefReceive("test.reply", calls[1][2]);
    off();
    window.g2oCefReceive("test.reply", calls[1][2]);
    assert.deepEqual(received, [text]);
    assert.throws(() => bridge.send("@ready", {}), /Invalid CEF event name/);
    assert.throws(() => bridge.send("test.echo", "a".repeat(16384)), /exceeds/);
    assert.equal(calls.length, 2);
});

test("the template can load in a normal browser without G2O", () => {
    const window = {};
    vm.runInNewContext(script, { window, console });
    assert.equal(window.GothicOnlineCef.connect(), false);
    assert.equal(window.GothicOnlineCef.send("test.echo", {}), false);
});

function openDemo({ inGame, loadTexts, overrides }) {
    const calls = [];
    const window = inGame ? { squirrel: { call: (...args) => calls.push(args) } } : {};
    const button = {
        disabled: true,
        hidden: true,
        addEventListener(event, callback) { this[event] = callback; }
    };
    const elements = { heading: {}, hint: {}, status: {}, response: { textContent: "" }, ping: button };
    const document = { documentElement: {}, getElementById: id => elements[id] };
    const context = vm.createContext({ window, document, console, setTimeout, clearTimeout });
    vm.runInContext(script, context);
    if (loadTexts) vm.runInContext(demoTexts, context);
    if (overrides) Object.assign(window.CefHelloTexts, overrides);
    vm.runInContext(demoScript, context);
    return { window, document, elements, calls };
}

test("the CEF sample renders game-mode text for connection and ping events", async () => {
    const overrides = {
        language: "fr",
        title: "Panneau de test",
        heading: "Panneau",
        hint: "Appuyez sur F6",
        pingButton: "Vérifier",
        connecting: "Connexion…",
        connected: "Bienvenue, {player} !",
        pong: "Réponse numéro {number}"
    };
    const { window, document, elements, calls } = openDemo({ inGame: true, loadTexts: true, overrides });
    assert.equal(document.documentElement.lang, overrides.language);
    assert.equal(document.title, overrides.title);
    assert.equal(elements.heading.textContent, overrides.heading);
    assert.equal(elements.hint.textContent, overrides.hint);
    assert.equal(elements.ping.textContent, overrides.pingButton);
    assert.equal(elements.ping.hidden, false);
    assert.equal(elements.ping.disabled, true);
    assert.equal(elements.status.textContent, overrides.connecting);
    assert.deepEqual(calls, [["g2oCefReady"]]);

    window.g2oCefReceive("demo.ready", JSON.stringify({ player: "<$&>" }));
    assert.equal(elements.status.textContent, "Bienvenue, <$&> !");
    assert.equal(elements.ping.disabled, false);
    const click = elements.ping.click();
    assert.equal(calls[1][0], "g2oCefRequest");
    const request = JSON.parse(calls[1][1]);
    assert.equal(request.name, "demo.ping");
    assert.deepEqual(request.payload, { number: 1 });
    window.g2oCefReceive("@response", JSON.stringify({ id: request.id, value: { number: 1 } }));
    await click;
    assert.equal(elements.response.textContent, "Réponse numéro 1");
});

test("the CEF sample reads its offline message and has no built-in text fallback", () => {
    const offline = openDemo({ inGame: false, loadTexts: true, overrides: { disconnected: "Offline copy" } });
    assert.equal(offline.elements.status.textContent, "Offline copy");
    const { window, document, elements } = openDemo({ inGame: true, loadTexts: false });
    window.g2oCefReceive("demo.ready", '{"player":"Player"}');
    assert.equal(document.title, "");
    assert.equal(elements.heading.textContent, "");
    assert.equal(elements.status.textContent, "");
    assert.equal(elements.response.textContent, "");
    assert.equal(elements.ping.hidden, true);
});

test("browser requests correlate replies and cancel on timeout, abort or close", async () => {
    const calls = [];
    const pageEvents = {};
    const window = {
        squirrel: { call: (...args) => calls.push(args) },
        addEventListener: (name, handler) => { pageEvents[name] = handler; }
    };
    vm.runInNewContext(script, { window, console, setTimeout, clearTimeout });
    const cef = window.GothicOnlineCef;
    await assert.rejects(cef.request("test.echo", {}), { code: "not_connected" });
    cef.connect();
    const first = cef.request("test.echo", { text: "Caf\u00e9" });
    const second = cef.request("test.echo", { text: "second" });
    const ids = calls.slice(1).map(call => JSON.parse(call[1]).id);
    assert.match(calls[1][1], /^[\u0000-\u007f]+$/u);
    window.g2oCefReceive("@response", JSON.stringify({ id: ids[1], value: "second" }));
    window.g2oCefReceive("@response", JSON.stringify({ id: ids[0], error: "handler_failed" }));
    assert.equal(await second, "second");
    await assert.rejects(first, { code: "handler_failed" });
    await assert.rejects(cef.request("test.echo", {}, { timeoutMs: 1 }), { code: "timeout" });
    assert.equal(calls.at(-1)[0], "g2oCefCancel");
    const controller = new AbortController();
    const aborted = cef.request("test.echo", {}, { signal: controller.signal });
    controller.abort();
    await assert.rejects(aborted, { code: "cancelled" });
    assert.equal(calls.at(-1)[0], "g2oCefCancel");
    const hidden = cef.request("test.echo", {});
    window.g2oCefClosed();
    await assert.rejects(hidden, { code: "page_closed" });
    const closing = cef.request("test.echo", {});
    pageEvents.pagehide();
    await assert.rejects(closing, { code: "page_closed" });
    assert.deepEqual(calls.at(-1), ["g2oCefClose"]);
});
