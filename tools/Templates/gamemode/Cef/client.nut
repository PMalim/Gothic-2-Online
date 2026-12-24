local browser = null;
addEventHandler("onKeyDown", function(key) {
    if (key != KEY_F6 || !("Browser" in getroottable())) return;
    if (browser == null) {
        browser = Browser(0, 0, 8192, 8192, "cef://panel.html");
        CSharpCef.attach(browser);
        browser.onRenderProcessTerminated = function(status) {
            CSharpCef.attach(null);
            browser = null;
            setCursorVisible(false);
        };
        browser.visible = true;
    } else {
        browser.visible = !browser.visible;
    }
    setCursorVisible(browser.visible);
    if (browser.visible) Browser.setActive(browser);
    else CSharpCef.closePage();
});
