// Assembly paths passed to csharpStart are relative to the server working directory.
// Keep this import before scripts whose onInit handlers need the C# gamemode.
csharpStart("gamemodes/HelloGothic.dll", "HelloGothic.Gamemode", 1250);

// Register after csharpStart, so the C# onExit handlers run before shutdown.
addEventHandler("onExit", function() {
    csharpStop();
}, 2147483647);
