// Varianta C: planeta
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace Egc;

public sealed class PlanetScene : Scene
{
    private const string NewPlanet = "planetă nouă";
    private const string ToggleClouds = "nori: arată / ascunde";

    private Material _planet = null!;
    private Tween _seed = null!;     
    private Tween _clouds = null!;  
    private bool _cloudsOn = true;
    private int _planetNumber = 1;
    private readonly Random _random = new();

    public override string Name => "planeta";

    public override IEnumerable<string> ActionNames => new[] { NewPlanet, ToggleClouds };

    public override string Status => $"planeta #{_planetNumber} | nori: {(_cloudsOn ? "da" : "nu")}";

    protected override void Load(Input input)
    {
        CameraPosition = new Vector3(0.0f, 0.6f, 4.5f);
        CameraTarget = Vector3.Zero;

        input.Bind(NewPlanet, Keys.G);
        input.Bind(ToggleClouds, Keys.Space);

        Mesh sphere = AddMesh(Shapes.ShadedSphere(1.0f, 96, 48));

        // Parametri reglabili cu săgețile (Param): 5 (4 float + 1 int)
        _planet = AddMaterial("planetă", "procedural.vert", "planet.frag")
            .Param("uSeaLevel", 0.30f, 0.70f, 0.50f)
            .Param("uIceLat", 0.40f, 1.00f, 0.82f)
            .Param("uScale", 0.5f, 6.0f, 2.2f)
            .Param("uOctaves", 1, 8, 5)
            .Param("uCloudSpeed", 0.0f, 0.5f, 0.05f);

        var seed0 = new Vector3(3.7f, 1.3f, 8.1f);
        _planet.Uniforms.Set("uSeed", seed0);
        _planet.Uniforms.Set("uSpin", 0.08f);
        _planet.Uniforms.Set("uCloudAmount", 1.0f);

        _seed = new Tween(seed0, seed0, 2.5f, Easing.EaseInOut);
        _clouds = Tween.Float(1.0f, 1.0f, 0.8f, Easing.EaseInOut);

        AddObject("planetă", sphere, _planet);
    }

    public override void Update(float dt, Input input)
    {
        base.Update(dt, input);

        if (input.WasPressed(NewPlanet))
        {
            var target = new Vector3(Rnd(), Rnd(), Rnd());
            _seed.GoTo(target, 2.5f);
            _planetNumber++;
            ConsolePanel.PrintMessage($"planeta #{_planetNumber}: sămânța → ({target.X:0.0}, {target.Y:0.0}, {target.Z:0.0})");
        }

        if (input.WasPressed(ToggleClouds))
        {
            _cloudsOn = !_cloudsOn;
            _clouds.GoTo(_cloudsOn ? 1.0f : 0.0f, 0.8f);
        }

        _seed.Update(dt);     
        _clouds.Update(dt);
        _planet.Uniforms.Set("uSeed", _seed.Value);
        _planet.Uniforms.Set("uCloudAmount", _clouds.Scalar);
    }

    private float Rnd() => _random.NextSingle() * 8.0f;

    public override IEnumerable<string> Describe()
    {
        foreach (string line in base.Describe()) yield return line;
        Vector3 s = _seed.Value;
        yield return $"Sămânța       : ({s.X:0.00}, {s.Y:0.00}, {s.Z:0.00})   planeta #{_planetNumber}";
        yield return $"Norii          : {(_cloudsOn ? "afișați" : "ascunși")} ({_clouds.Scalar:0.00})";
    }
}