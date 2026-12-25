using System.Diagnostics;
using System.Net;
using Feelgood.Atelier.Sidecar;
using Feelgood.Atelier.Sidecar.Api;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

// Explicit offline regression mode; never opens a listener or reads game assets.
if (args.Length == 1 && args[0] == "--selftest-rpf")
{
    var root = Path.Combine(Path.GetTempPath(), "Atelier RPF " + Guid.NewGuid().ToString("N"));
    try
    {
        Directory.CreateDirectory(Path.Combine(root, "Mixed Case"));
        var archive = CodeWalker.GameFiles.RpfFile.CreateNew(root, @"Mixed Case\Sample.RPF");
        var expected = Path.Combine(root, "Mixed Case", "Sample.RPF");
        if (!File.Exists(expected) || archive.GetPhysicalFilePath() != expected)
            throw new Exception("Physical archive path mismatch");
        var payload = System.Text.Encoding.UTF8.GetBytes("Atelier cross-platform archive fixture");
        var directory = CodeWalker.GameFiles.RpfFile.CreateDirectory(archive.Root, "Textures");
        CodeWalker.GameFiles.RpfFile.CreateFile(directory, "Sample.BIN", payload);
        var manager = new CodeWalker.GameFiles.RpfManager();
        var errors = new List<string>();
        manager.Init(root, _ => {}, errors.Add, buildIndex: false);
        if (errors.Count != 0 || !manager.RpfDict.ContainsKey(@"mixed case\sample.rpf"))
            throw new Exception("Archive discovery failed: " + string.Join("; ", errors));
        var indexed = manager.RpfDict[@"mixed case\sample.rpf"];
        var entry = indexed.AllEntries.OfType<CodeWalker.GameFiles.RpfFileEntry>()
            .Single(e => e.NameLower == "sample.bin");
        var extracted = indexed.ExtractFile(entry);
        if (extracted == null || !payload.SequenceEqual(extracted))
            throw new Exception("Archive payload round-trip mismatch");
        Console.WriteLine("RPF creation, discovery and extraction passed");

        // PPM is a simple lossless RGB fixture, independent of image encoders.
        var source = Path.Combine(root, "Colour Fixture.ppm");
        File.WriteAllBytes(source, System.Text.Encoding.ASCII.GetBytes("P6\n8 8\n255\n")
            .Concat(Enumerable.Range(0, 64).SelectMany(_ => new byte[] { 240, 32, 16 })).ToArray());
        var ytdBytes = Feelgood.Atelier.Sidecar.Engine.Build.TattooTextureBuilder.BuildYtd(
            source, "fixture", 8, "BC3");
        var metadata = Feelgood.Atelier.Sidecar.Parsing.YtdParser.Parse(ytdBytes);
        if (metadata.Count != 1)
            throw new Exception("YTD texture count mismatch");
        var resource = CodeWalker.GameFiles.RpfFile.CreateResourceFileEntry(ref ytdBytes, 0);
        var ytd = CodeWalker.GameFiles.RpfFile.GetFile<CodeWalker.GameFiles.YtdFile>(
            resource, CodeWalker.GameFiles.ResourceBuilder.Decompress(ytdBytes));
        var texture = ytd.TextureDict.Textures.data_items.Single();
        var pixels = CodeWalker.Utils.DDSIO.GetPixels(texture, 0);
        if (texture.Name != "fixture" || texture.Width != 8 || texture.Height != 8 ||
            pixels == null || pixels.Length != 8 * 8 * 4 ||
            pixels[2] < 200 || pixels[0] > 60 || pixels[1] > 70 || pixels[3] < 240)
            throw new Exception("YTD colour or metadata round-trip mismatch");
        Console.WriteLine("YTD encoding, decoding and colour round-trip passed");

        // A synthetic indexed triangle, with no proprietary meshes or shaders.
        var mesh = CodeWalker.GameFiles.XmlYdd.GetYdd("""
            <DrawableDictionary>
              <Item>
                <Name>fixture_triangle</Name>
                <DrawableModelsHigh>
                  <Item><Geometries><Item>
                    <VertexBuffer>
                      <Layout type="GTAV1"><Position /><TexCoord0 /></Layout>
                      <Data>
                        0 0 0 0 0
                        1 0 0 1 0
                        0 1 0 0 1
                      </Data>
                    </VertexBuffer>
                    <IndexBuffer><Data>0 1 2</Data></IndexBuffer>
                  </Item></Geometries></Item>
                </DrawableModelsHigh>
              </Item>
            </DrawableDictionary>
            """);
        var meshBytes = mesh.Save();
        var stats = Feelgood.Atelier.Sidecar.Parsing.YddParser.Parse(meshBytes);
        if (stats.Count != 1)
            throw new Exception("YDD drawable count mismatch");
        var preview = Feelgood.Atelier.Sidecar.Engine.GlbBuilder.Build(meshBytes, Feelgood.Atelier.Sidecar.Engine.Build.TattooTextureBuilder.BuildYtd(source, "fixture", 8, "BC3"), null,
            Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
        if (preview.VertexCount != 3 || preview.PolyCount != 1)
            throw new Exception("GLB geometry count mismatch");
        var glb = preview.Glb;
        if (glb.Length < 20 || System.Text.Encoding.ASCII.GetString(glb, 0, 4) != "glTF" ||
            BitConverter.ToUInt32(glb, 4) != 2 || BitConverter.ToUInt32(glb, 8) != glb.Length)
            throw new Exception("Invalid GLB header");
        var jsonLength = checked((int)BitConverter.ToUInt32(glb, 12));
        using var document = System.Text.Json.JsonDocument.Parse(glb.AsMemory(20, jsonLength));
        var primitive = document.RootElement.GetProperty("meshes")[0].GetProperty("primitives")[0];
        var accessors = document.RootElement.GetProperty("accessors");
        if (accessors[primitive.GetProperty("attributes").GetProperty("POSITION").GetInt32()].GetProperty("count").GetInt32() != 3 ||
            accessors[primitive.GetProperty("indices").GetInt32()].GetProperty("count").GetInt32() != 3)
            throw new Exception("GLB accessor count mismatch");
        if (!primitive.GetProperty("attributes").TryGetProperty("TEXCOORD_0", out _) ||
            !primitive.TryGetProperty("material", out var materialIndex))
            throw new Exception("GLB texture coordinates or material missing");
        var material = document.RootElement.GetProperty("materials")[materialIndex.GetInt32()];
        var textureIndex = material.GetProperty("pbrMetallicRoughness").GetProperty("baseColorTexture").GetProperty("index").GetInt32();
        var imageIndex = document.RootElement.GetProperty("textures")[textureIndex].GetProperty("source").GetInt32();
        var image = document.RootElement.GetProperty("images")[imageIndex];
        if (image.GetProperty("mimeType").GetString() != "image/png" || !image.TryGetProperty("bufferView", out _))
            throw new Exception("GLB embedded PNG missing");
        Console.WriteLine("YDD to textured GLB preview conversion passed");
        var meshEntry = CodeWalker.GameFiles.RpfFile.CreateResourceFileEntry(ref meshBytes, 0);
        var loadedMesh = CodeWalker.GameFiles.RpfFile.GetFile<CodeWalker.GameFiles.YddFile>(
            meshEntry, CodeWalker.GameFiles.ResourceBuilder.Decompress(meshBytes));
        var geometry = loadedMesh.Drawables.Single().DrawableModels.High.Single().Geometries.Single();
        if (geometry.VertexData.VertexCount != 3 ||
            !geometry.IndexBuffer.Indices.SequenceEqual(new ushort[] { 0, 1, 2 }))
            throw new Exception("YDD geometry round-trip mismatch");
        Console.WriteLine("YDD indexed triangle round-trip passed");
        var exportRoot = Path.Combine(root, "Export");
        var sourceMesh = Path.Combine(root, "fixture.ydd");
        File.WriteAllBytes(sourceMesh, mesh.Save());
        var sourceTexture = Path.Combine(root, "fixture.ytd");
        File.WriteAllBytes(sourceTexture, Feelgood.Atelier.Sidecar.Engine.Build.TattooTextureBuilder.BuildYtd(source, "fixture", 8, "BC3"));
        var gender = new Feelgood.Atelier.Sidecar.Engine.Build.BuildPlanGender
        {
            Gender = "female", PedName = "mp_f_freemode_01", GenderLetter = "f", DlcName = "fixture",
            Components = new() { new("fixture", 11, "jbib", 0, 1, false, false, false) },
            Props = new()
        };
        var plan = new Feelgood.Atelier.Sidecar.Engine.Build.BuildPlan
        {
            Options = new("fivem", "fixture", "fixture", true, 256),
            Warnings = new(), Tattoos = new("fixture", new()), Project = new("fixture", "Fixture", new()),
            Parts = new() { new() {
                FolderName = "fixture", DlcName = "fixture", Genders = new() { gender },
                ReplaceGenders = new(), AddonDrawableCount = 1, ReplaceDrawableCount = 0,
                Files = new() { new(sourceMesh, "mp_f_freemode_01_fixture^jbib_000_u.ydd", "jbib_000_u.ydd", "female", false, false, Feelgood.Atelier.Sidecar.Engine.Build.PlanFileKind.Ydd),
                    new(sourceTexture, "mp_f_freemode_01_fixture^jbib_diff_000_a_uni.ytd", "jbib_diff_000_a_uni.ytd", "female", false, false, Feelgood.Atelier.Sidecar.Engine.Build.PlanFileKind.Ytd) }
            } }
        };
        Feelgood.Atelier.Sidecar.Engine.Build.Targets.FivemBuilder.Build(plan, exportRoot, (_, _, _, _, _) => {});
        var resourceRoot = Path.Combine(exportRoot, "fixture");
        if (!File.Exists(Path.Combine(resourceRoot, "fxmanifest.lua")) ||
            !File.Exists(Path.Combine(resourceRoot, "stream", "mp_f_freemode_01_fixture.ymt")) ||
            !File.ReadAllBytes(Path.Combine(resourceRoot, "stream", "mp_f_freemode_01_fixture^jbib_000_u.ydd")).SequenceEqual(File.ReadAllBytes(sourceMesh)))
            throw new Exception("FiveM export fixture mismatch");
        if (!File.ReadAllBytes(Path.Combine(resourceRoot, "stream", "mp_f_freemode_01_fixture^jbib_diff_000_a_uni.ytd")).SequenceEqual(File.ReadAllBytes(sourceTexture)))
            throw new Exception("FiveM texture export mismatch");
        var tattooPlan = new Feelgood.Atelier.Sidecar.Engine.Build.BuildPlan
        {
            Options = new("fivem", "tatfixture", "tatfixture", true, 256, true),
            Warnings = new(), Project = new("tatfixture", "Tattoo Fixture", new()),
            Tattoos = new("tatfixture", new() { new(0, "tatfixture_tat_000", source,
                "ZONE_TORSO", "ZONE_TORSO", "FACING_FRONT", "TYPE_TATTOO", "both",
                "fixture_M", "fixture_F", "Fixture", "Fixture", 0, 0, 0, 1, 1, 0) }),
            Parts = new() { new() { FolderName = "tatfixture", DlcName = "tatfixture",
                Genders = new(), ReplaceGenders = new(), Files = new(),
                AddonDrawableCount = 0, ReplaceDrawableCount = 0 } }
        };
        Feelgood.Atelier.Sidecar.Engine.Build.Targets.FivemBuilder.Build(tattooPlan, exportRoot, (_, _, _, _, _) => {});
        var tattooRoot = Path.Combine(exportRoot, "tatfixture");
        if (!File.Exists(Path.Combine(tattooRoot, "tatfixture_overlays.xml")) ||
            !File.Exists(Path.Combine(tattooRoot, "shop_tattoo.meta")) ||
            !File.Exists(Path.Combine(tattooRoot, "tattoos.json")) ||
            Feelgood.Atelier.Sidecar.Parsing.YtdParser.Parse(File.ReadAllBytes(Path.Combine(tattooRoot, "stream", "tatfixture_tat_000.ytd"))).Count != 1)
            throw new Exception("Tattoo export fixture mismatch");
        Console.WriteLine("Tattoo resource generation passed");
        Console.WriteLine("FiveM resource and YMT generation passed");
    }
    finally { Directory.Delete(root, true); }
    return;
}

// Optional local asset verification; no game installation or network required.
if (args.Length == 3 && args[0] == "--selftest-assets")
{
    var drawable = File.ReadAllBytes(args[1]);
    var textures = File.ReadAllBytes(args[2]);
    var meshes = Feelgood.Atelier.Sidecar.Parsing.YddParser.Parse(drawable);
    var images = Feelgood.Atelier.Sidecar.Parsing.YtdParser.Parse(textures);
    var result = Feelgood.Atelier.Sidecar.Engine.GlbBuilder.Build(drawable, textures, null,
        Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance);
    if (meshes.Count == 0 || images.Count == 0 || result.VertexCount == 0 || result.PolyCount == 0)
        throw new Exception("Asset preview contains no usable geometry or textures");
    Console.WriteLine($"Asset verification: {meshes.Count} drawables, {images.Count} textures, {result.VertexCount} vertices, {result.PolyCount} triangles");
    return;
}

var builder = WebApplication.CreateBuilder(args);

// stdout is reserved for the single FG_SIDECAR_READY handshake line that the
// Tauri host parses; route ALL console logging to stderr instead.
builder.Logging.ClearProviders();
builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);

// The ASP.NET pipeline logs every single request several times over at
// Information ("Request starting/finished", CORS, endpoint execution, result
// serialization). With per-keystroke preview requests and the SSE build
// stream that is ~98% of everything the host records — it drowns the app's
// own messages in the live log window and costs IPC per line. Our categories
// (Atelier.* / Feelgood.*) are untouched.
builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
builder.Logging.AddFilter("System", LogLevel.Warning);

// Default: ephemeral loopback port (port 0, resolved after startup).
// FG_SIDECAR_DEV_PORT pins a fixed port for manual development.
var port = 0;
var devPortRaw = Environment.GetEnvironmentVariable("FG_SIDECAR_DEV_PORT");
if (!string.IsNullOrWhiteSpace(devPortRaw))
{
    if (int.TryParse(devPortRaw, out var devPort) && devPort is > 0 and < 65536)
        port = devPort;
    else
        Console.Error.WriteLine($"warn: ignoring invalid FG_SIDECAR_DEV_PORT '{devPortRaw}'");
}

// Fail closed: without a token, any local website could hit the loopback
// port cross-origin (CORS is wide open by design). Tauri always sets the
// token; tokenless runs are only allowed as EXPLICIT dev mode (fixed port).
if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("FG_SIDECAR_TOKEN")) && port == 0)
{
    Console.Error.WriteLine(
        "error: FG_SIDECAR_TOKEN is not set. Refusing to start without auth — " +
        "set FG_SIDECAR_TOKEN, or set FG_SIDECAR_DEV_PORT for an explicit (tokenless) dev run.");
    Environment.Exit(1);
}

// Die with the host: when the Tauri app is force-killed or crashes, its
// RunEvent::Exit cleanup never runs and an orphaned sidecar keeps
// target/debug/fg-atelier-sidecar.exe locked — breaking the next `tauri dev`
// build (tauri-build cannot overwrite the binary). The host passes its PID.
var parentPidRaw = Environment.GetEnvironmentVariable("FG_SIDECAR_PARENT_PID");
if (int.TryParse(parentPidRaw, out var parentPid) && parentPid > 0)
{
    try
    {
        var parent = Process.GetProcessById(parentPid);
        parent.EnableRaisingEvents = true;
        parent.Exited += (_, _) =>
        {
            Console.Error.WriteLine("info: host process exited — shutting down sidecar");
            Environment.Exit(0);
        };
        if (parent.HasExited) Environment.Exit(0);
    }
    catch (ArgumentException)
    {
        Console.Error.WriteLine("info: host process already gone — shutting down sidecar");
        Environment.Exit(0);
    }
}

builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, port));

builder.Services.AddSingleton<AppState>();
// Singleton: holds the lazily initialized (expensive) CodeWalker GameFileCache.
builder.Services.AddSingleton<Feelgood.Atelier.Sidecar.Engine.PedBodyService>();
// Singleton: per-(ped, pose) baked skinning matrices for posed previews.
builder.Services.AddSingleton<Feelgood.Atelier.Sidecar.Engine.Pose.PoseEngine>();
// Singleton: in-memory build job registry (one running build per process).
builder.Services.AddSingleton<BuildJobStore>();
builder.Services.AddCors();

var app = builder.Build();

// The Tauri webview calls us cross-origin (http://localhost:1420 in dev,
// tauri://localhost in prod). Without CORS headers WebView2 blocks every
// response and the app shows the sidecar as unreachable. Loopback-only
// binding + the shared token are the actual access control; CORS origin
// restrictions add nothing here.
app.UseCors(policy => policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()
    // Custom response headers (preview mesh stats) must be exposed explicitly
    // or the webview's fetch() cannot read them.
    .WithExposedHeaders("X-FG-Vertex-Count", "X-FG-Poly-Count", "X-FG-Appearance-Fallbacks", "X-FG-Transient-Degraded"));

app.UseMiddleware<TokenAuthMiddleware>();

app.MapHealthEndpoints();
app.MapConfigEndpoints();
app.MapParseEndpoints();
app.MapImportEndpoints();
app.MapPreviewEndpoints();
app.MapBuildEndpoints();

app.Lifetime.ApplicationStarted.Register(() =>
{
    var addresses = app.Services.GetRequiredService<IServer>()
        .Features.Get<IServerAddressesFeature>()?.Addresses;
    var boundPort = addresses?
        .Select(address => Uri.TryCreate(address, UriKind.Absolute, out var uri) ? uri.Port : 0)
        .FirstOrDefault(p => p > 0) ?? 0;

    // EXACTLY one stdout line - the host parses this to discover the port.
    Console.Out.WriteLine($"FG_SIDECAR_READY port={boundPort}");
    Console.Out.Flush();

    app.Logger.LogInformation("atelier sidecar v{Version} listening on 127.0.0.1:{Port}",
        HealthEndpoints.Version, boundPort);
});

app.Run();
