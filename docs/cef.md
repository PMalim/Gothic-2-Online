# Connect a C# game mode to CEF

The bridge uses the game's existing connection. C# sends named JSON events to the player's Squirrel client, and the client forwards them to the in-game browser. JavaScript sends named events back through the same route.

## Run the example

1. Install the [Gothic Online CEF client module](https://docs.gothic-online.com/0.4.0/resources/client-modules/#cef) as directed by its release. The game client needs the matching CEF binaries and resources.
2. Copy the plugin package's `modules/`, `gamemodes/` and `scripts/` directories into the G2O server directory.
3. Add the CEF module and example import directly under `<server>` in the server's root `config.xml`. Use the example import in place of `scripts/csharp.xml`.

   ```xml
   <module src="CEF.dll" type="client" />
   <import src="scripts/cef-example/example.xml" />
   ```

   G2O resolves module paths relative to the XML file that declares them. The root declaration loads `Multiplayer/modules/CEF.dll` on the client. Keep it in the root configuration when using the CEF project template too.

4. Start the server, join from the game client and press **F6**. The panel reports when it has received the server's reply to the ready event. Click **Send a ping** to test a round trip.

Edit `examples/CefHello/web/CEF-HELLO-TEXTS.JS` before publishing to change the title, labels and connection messages. In the packaged `scripts/cef-example/resources/CEF_HELLO.ZIP`, the file is at `_WORK/DATA/WEB/CEF-HELLO-TEXTS.JS`. The available placeholders are `{player}` in `connected` and `{number}` in `pong`.

## Use the bridge in your own game mode

Register events when the game mode starts. Use `Send` for one player and `Broadcast` for all connected players. The optional `OnReady` callback runs when a page connects or reloads and can send its initial state.

```csharp
server.Cef.OnReady(player => server.Cef.Send(player, "panel.initial", new { title = gameTexts.QuestLogTitle }));
server.Cef.On<RefreshRequest>("panel.refresh", (player, request) =>
{
    // Load state the player is allowed to see.
    server.Cef.Send(player, "panel.updated", new { request.Page });
});

public sealed record RefreshRequest(int Page);
```

Generate the client protocol from your published game mode. The `--cef` flag includes the two CEF messages alongside your existing `[Message]` types. Keep the optional channel number in sync with `server.Network.Channel` if you use a custom value.

```shell
dotnet run --project tools/ProtocolGen -c Release -- path/to/MyGame.dll path/to/protocol.g.nut --cef
```

Load the generated script before `scripts/cef/bridge.nut` in your client XML. Create a local CEF page with `Browser` and give the browser to the Squirrel bridge with `CSharpCef.attach(browser)`. Call `CSharpCef.attach(null)` when the browser is discarded. The game mode controls browser visibility, keyboard focus and the cursor.

Place `CSHARP-CEF.JS` in your UI archive alongside your HTML, CSS and JavaScript. For the `cef://` scheme, use the G2O web resource directory `_WORK/DATA/WEB/` and uppercase archive entry names, as shown by the sample ZIP.

```js
const cef = window.GothicOnlineCef;
cef.on("panel.initial", payload => { document.querySelector("h1").textContent = payload.title; });
cef.on("panel.updated", payload => { console.log(payload.page); });
cef.connect();
document.querySelector("button").onclick = () => cef.send("panel.refresh", { page: 1 });
```

Each incoming name has one registered C# handler and the returned subscription can be disposed. JavaScript's `on` returns an unsubscribe function. Register browser listeners before calling `connect()`. The Squirrel bridge queues up to 32 server events while the browser is getting ready, then delivers them in order.

Event names use up to 64 ASCII letters, digits or `.`, `_`, `-`, `:` characters. JSON is transported as ASCII text with Unicode escapes and is limited to 16 KiB per event. The server processes up to 32 incoming CEF events per player per second. The CEF envelopes use protocol IDs 65533 and 65534. Validate permissions and payload values in the game mode before changing player or world state.

## Request a reply from C#

Register a typed request handler with `OnRequest<TRequest, TResponse>`. It starts on the game thread and receives a cancellation token for asynchronous work.

```csharp
server.Cef.OnRequest<Ping, Ping>("panel.ping", (_, ping, _) => Task.FromResult(ping));

public sealed record Ping(int Number);
```

```js
const reply = await cef.request("panel.ping", { number: 1 }, { timeoutMs: 3000 });
```

JavaScript requests accept an optional `signal` from an `AbortController`. The client defaults to five seconds and accepts 1–30,000 milliseconds. The server allows 16 pending requests per player for its attached page, with a 30-second deadline for each handler. Use `CSharpCef.closePage()` when hiding a panel and `CSharpCef.attach(null)` when discarding it. Closing, replacing or reloading a page, disconnecting and stopping the game mode cancel the outstanding server requests. Pass the token into asynchronous APIs to stop their work.

Promise rejections expose a machine-readable `code` such as `timeout`, `cancelled`, `page_closed` or `handler_failed`. Map codes to game-mode text in the browser. Exceptions stay in the server log.

With hot reload, supply source-generated JSON metadata for the request and response types as the last two arguments to `OnRequest`. The CEF project template shows this setup.
