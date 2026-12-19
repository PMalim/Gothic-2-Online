local browser = null;
local visible = false;

function openCefExample() {
    if (!("Browser" in getroottable())) {
        print("[C# CEF] Install the G2O CEF client module to open the example.");
        return;
    }
    browser = Browser(0, 0, 8192, 8192, "cef://cef-hello.html");
    CSharpCef.attach(browser);
    browser.onLoad = function(status) {
        if (status < 0 || status >= 400) print("[C# CEF] Example page failed to load: " + status);
    };
    browser.onRenderProcessTerminated = function(status) {
        if (visible) setCursorVisible(false);
        visible = false;
        CSharpCef.attach(null);
        browser = null;
    };
}

addEventHandler("onKeyDown", function(key) {
    if (key != KEY_F6) return;
    if (browser == null) openCefExample();
    if (browser == null) return;
    visible = !visible;
    browser.visible = visible;
    setCursorVisible(visible);
    if (visible) Browser.setActive(browser);
    else CSharpCef.closePage();
});
