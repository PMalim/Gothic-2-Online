# Add a creature and package its assets as a VDF

This guide adds a new Daedalus instance, packages it for G2O 0.4.2.0, and spawns it from C#. Start with the [local game-mode setup](quickstart.md). The first pass uses the wolf model already present in your Gothic II client. Once that works, follow the custom-model section to give the creature your own mesh, textures and animations.

## 1. Keep source assets apart from the files you ship

The following layout is one way to organize the `MyGame` project. Use a separate Gothic II: Night of the Raven modding installation for building and previewing your assets.

```text
MyGame/
  assets/
    creatures/stonewolf/
      source/           # Blender project, source textures, animation sources
      exports/          # ASC models and clips, MDS, compiled textures
    daedalus/           # Your .d files and any changes to the .src lists
    staging/            # Files selected for the next VDF
  release/
    MYGAME_CREATURES.VDF
    data.xml            # Exported with the client that loaded this VDF
```

Use a project prefix such as `MYGAME_` for custom file names and instance names. G2O resolves VDF entries by file name, so two assets with the same base name can collide even when you keep them in different source folders. Keep the editable sources and the selected VDF inputs so you can rebuild the addon later. Include assets you are allowed to distribute. [G2O resource formats](https://docs.gothic-online.com/0.4.0/multiplayer/resources/#vdf)

## 2. Add the first Daedalus instance

In the Gothic II Addon script tree, add `STORY/NPC/Monster/MST_Z_MYGAME_STONEWOLF.d` under `_work/Data/Scripts/Content/`.

```daedalus
INSTANCE MYGAME_STONEWOLF (Mst_Default_Wolf)
{
    B_SetVisuals_Wolf();
};
```

`Mst_Default_Wolf` and `B_SetVisuals_Wolf` must already be defined in your script set. Check `Gothic.src` for the monster-file wildcard or add an explicit entry after the base wolf definitions if your list uses explicit paths. Include the file once and make sure its dependencies compile first. [Daedalus compilation and .src files](https://gothic-modding-community.github.io/gmc/zengin/scripts/general_info/compilation/)

From the modding installation, launch the configured Gothic II Addon game with script reparsing enabled. The engine flag is `-zreparse`. Fix any parser errors, then copy the new `_work/Data/Scripts/_compiled/GOTHIC.DAT` to `assets/staging/`. Verify that the compiler wrote a fresh DAT before packaging it. The game loads the compiled DAT. [Daedalus tools and script workflow](https://gothic-modding-community.github.io/gmc/zengin/scripts/)

For this first pass, the VDF input is just `GOTHIC.DAT`. The client already has the base wolf visuals. Build all custom NPC and item instances into one `GOTHIC.DAT` for your game mode. Keep one active copy across its VDFs so two volumes cannot supply different versions of the same symbol table.

## 3. Give the creature an original model

You can keep the first instance while working on a new visual. Use Blender with a ZenGin-compatible exporter such as KrxImpExp. Preview the model in a local test client before adding it to the multiplayer package. [ZenGin skeletal animation formats and tools](https://gothic-modding-community.github.io/gmc/zengin/anims/)

| Asset | What goes into it |
| --- | --- |
| Body ASC | The skinned mesh and skeleton used by the creature. Fit the weights to the rig and check the scale, facing and placement of the root bone. |
| Animation ASCs | Individual clips exported on that same rig. Start with idle, movement, attack and death. Keep the names, transitions and event frames expected by the behavior you are adapting. |
| MDS | Registers the mesh, maps the clips to engine animation names and defines transitions and event tags. Use a compatible model script as your reference. |
| Compiled texture | If a material references `MYGAME_STONEWOLF_SKIN.TGA`, include the matching `MYGAME_STONEWOLF_SKIN-C.TEX`. Check exported ASC material references for renamed images or suffixes such as `.001`. |

For example, this fragment registers the body and maps one exported clip to a stand animation. In the full MDS, keep the state names and transitions required by your creature's behavior, including the movement, attack and death states.

```text
Model ("MYGAME_STONEWOLF")
{
    meshAndTree ("MYGAME_STONEWOLF_BODY.ASC" DONT_USE_MESH)
    registerMesh ("MYGAME_STONEWOLF_BODY.ASC")
    aniEnum
    {
        ani ("S_STAND" 1 "S_STAND" 0.1 0.1 M. "MYGAME_STONEWOLF_IDLE.ASC" F 0 -1)
    }
}
```

Once the new model works in the test client, point the Daedalus instance at it and recompile `GOTHIC.DAT`. Replace the call to `B_SetVisuals_Wolf()` with the visual setup for your own exports. These names must match your MDS and the body mesh it registers.

```daedalus
Mdl_SetVisual(self, "MYGAME_STONEWOLF.MDS");
Mdl_SetVisualBody(self, "MYGAME_STONEWOLF_BODY", DEFAULT, DEFAULT, "", DEFAULT, DEFAULT, -1);
```

For a source-format addon, put your MDS, every body and clip ASC it references, and the compiled textures into the VDF with the updated DAT. If you ship precompiled model files, build a matching set from the same exports and replace it as a unit. Check for outdated compiled copies when an ASC or MDS change appears to have no effect. [MDS syntax](https://gothic-modding-community.github.io/gmc/zengin/anims/mds/) · [ZenGin textures](https://zk.gothickit.dev/engine/formats/texture/)

## 4. Build and inspect the VDF

With [GothicVDFS](https://gothic-modding-community.github.io/gmc/cs/zengin/tools/vdfs_tools/gothic_vdfs/), open **Builder** and point **Root Path** to your staging directory. Set **Filename** to `release/MYGAME_CREATURES.VDF` in your project and add the staged file names to the search list. Use **Build Volume**, then reopen the finished VDF in **Viewer** and check its entries. Save the builder configuration as a `.vm` file if you want to rebuild it from the command line.

In Viewer, check that the volume contains exactly one copy of `GOTHIC.DAT`. For a custom visual, also verify the MDS, exported mesh and clips, and textures.

Use the same staging process for textures, static meshes and items. A replacement texture only needs its matching file in the addon. A new item instance also needs an updated `GOTHIC.DAT` and a fresh server `data.xml`. For CEF HTML, CSS and JavaScript, use the ZIP layout in the [CEF guide](cef.md), which preserves the client's web-resource paths.

## 5. Register the resource and regenerate server data

Stop the development server. Copy the finished VDF to `server/resources/` and add a resource entry inside the root `server/config.xml`. For an entry in an imported XML file, the path is relative to that XML instead.

```xml
<resource vdf="resources/MYGAME_CREATURES.VDF" />
```

Generate a fresh `data.xml` with the client that loads this addon. The file maps instance names and model data to the version of `GOTHIC.DAT` that players receive.

1. Enable `<debug>true</debug>` on a local G2O test server configured with the same VDF. If the previous `data.xml` prevents startup or joining, use a temporary test config with the resource and without the stale data import or custom game mode.
2. Join and wait for the resource to load. Open the client developer console with **Ctrl + tilde** and run `generate data`.
3. Check that the generated `Multiplayer/data.xml` contains `MYGAME_STONEWOLF` in its NPC list. Copy that file to the server root as `data.xml`.
4. Restore the game-mode import and `<data src="data.xml" />`, turn off debug mode and restart. Deploy the VDF and its matching `data.xml` together whenever compiled game scripts change.

`mds.xml` is separate from the generated data. Keep it when starting from the official server config and update its list when you introduce registered overlays used by your server. [G2O server configuration](https://docs.gothic-online.com/0.4.2/server-manual/configuration/) · [Client data export](https://docs.gothic-online.com/0.4.2/client-manual/console-commands/#generate-data)

## 6. Spawn the creature with the C# SDK

In the project from the quickstart, add the following properties to `GameSettings`. Keep the existing JSON source-generation context.

```csharp
public required string CreatureName { get; init; }
public required string CreatureInstance { get; init; }
```

Add these keys to the existing `gamemode.json` object.

```json
{
  "creatureName": "Stone wolf",
  "creatureInstance": "MYGAME_STONEWOLF"
}
```

In the `Gamemode` class, add `private Server host = null!;` and assign `host = server;` inside `Start(Server server)`. Keep `server.Commands.Register(this)` from the template. Add this command for local testing.

```csharp
[Command("testcreature")]
private void SpawnTestCreature(Player player)
{
    if (!player.IsSpawned) return;

    Position origin = player.Position;
    Position facing = player.Facing;
    Npc creature = host.Npcs.Create(settings.CreatureName, new NpcInstance(settings.CreatureInstance));
    creature.World = player.World;
    creature.VirtualWorld = player.VirtualWorld;
    creature.Position = new Position(origin.X + facing.X * 250, origin.Y, origin.Z + facing.Z * 250);
    creature.Spawn();
}
```

Publish the game mode, restart with the new resources, and join the server. In a clear, level area, enter `/testcreature`. The command places the creature about 2.5 metres in front of you. That confirms its instance and visual load. For combat, movement and patrols, add behavior through the game mode's NPC action logic and test with a player in streaming range who can host the NPC. [G2O NPC action model](https://docs.gothic-online.com/0.4.0/multiplayer/npc-action-model/)

## Iterating on the addon

For C# behavior changes, use [hot reload](quickstart.md#4-publish-a-change-with-hot-reload). For VDF, DAT and model changes, stop the test server, update the resource and restart both the server and client. If the server continues to serve an older resource, move its generated `cache/` directory aside while stopped. On the test client, inspect the addon under `Multiplayer/Store/IP_Port/` and move aside older copies of your addon or stale compiled files for your creature under `_work/Data/Anims/_compiled/`. Check that an older MSB or compiled animation is also absent from the VDF you are testing.

| Symptom | First check |
| --- | --- |
| The client never downloads the VDF | Inspect the server's resource list on startup and check the path relative to the XML declaring it. |
| The server rejects the instance | Confirm the exact instance name in the generated `data.xml`, and that the client loaded the VDF that matches it. |
| The wrong model appears or the NPC is invisible | Verify the DAT version, the MDS and registered body names, and the world and virtual world used when spawning. |
| The creature is white or has the wrong texture | Match ASC material references against the `-C.TEX` files in the VDF and look for duplicate names. |
| The creature is stuck in a bind pose or animations are stale | Check the rig, MDS clip names, expected animation tags, and stale compiled files. |
| The creature renders but does not move or fight | Check game-mode behavior, queued NPC actions and whether a client is hosting the NPC. |
