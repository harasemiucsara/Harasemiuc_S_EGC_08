// Varianta C: roata panoramică
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace Egc;

/// <summary>
/// Roata panoramică: butucul (un pivot) se rotește și poartă spițele, janta și 8 cabine.
/// Fiecare cabină stă pe un pivot care se rotește invers față de roată, deci cabina rămâne verticală.
/// </summary>
public sealed class RoataPanoramica : Scene
{
    // Acțiunile scenei (apar în meniul H).
    private const string SpeedUp = "roata mai repede (viteza țintă +)";
    private const string SpeedDown = "roata mai încet (viteza țintă -)";
    private const string Stop = "oprește roata (lin)";
    private static readonly string[] CabinActions =
        Enumerable.Range(1, 8).Select(n => $"cabina {n} la peron").ToArray();

    private const int CabinCount = 8;
    private const float Radius = 5.0f;          // raza roții
    private const float HubHeight = 6.2f;       // înălțimea butucului față de sol
    private const float MaxSpeed = 60.0f;       // grade pe secundă
    private const float TargetRate = 25.0f;     // cât se schimbă viteza țintă pe secundă când ții săgeata
    private const float Smoothing = 1.5f;       // k din formula v ← v + (v_țintă − v)·(1 − e^(−k·dt))
    private const float SnapSpeed = 120.0f;     // grade pe secundă la aducerea unei cabine jos

    private SceneObject _hub = null!;
    private readonly SceneObject[] _cabinPivots = new SceneObject[CabinCount];
    private readonly SceneObject[] _cabins = new SceneObject[CabinCount];

    private float _angle;          // unghiul roții, în grade
    private float _speed;          // viteza reală, grade pe secundă
    private float _targetSpeed;    // viteza țintă

    // Aducerea unei cabine la peron: un Tween pe unghiul roții (valoarea e în componenta X).
    private readonly Tween _snap = new(Vector3.Zero, Vector3.Zero, 1.0f, Easing.EaseInOut);
    private bool _snapping;
    private int _snapCabin;

    public override string Name => "roata panoramică";

    public override IEnumerable<string> ActionNames =>
        new[] { SpeedUp, SpeedDown, Stop }.Concat(CabinActions);

    public override string Status =>
        $"v = {_speed:F0}°/s (țintă {_targetSpeed:F0}) | jos: cabina {BottomCabin + 1}";

    /// <summary>Cabina cea mai apropiată de peron (cabina i ajunge jos când unghiul roții este -i·45°).</summary>
    private int BottomCabin
    {
        get
        {
            int i = (int)MathF.Round(-_angle / 45.0f);
            return ((i % CabinCount) + CabinCount) % CabinCount;
        }
    }

    public override void Load(Input input)
    {
        CameraPosition = new Vector3(5.0f, 6.0f, 20.0f);
        CameraTarget = new Vector3(0.0f, 5.2f, 0.0f);

        input.Bind(SpeedUp, Keys.Up);
        input.Bind(SpeedDown, Keys.Down);
        input.Bind(Stop, Keys.Space);
        for (int i = 0; i < CabinCount; i++)
        {
            input.Bind(CabinActions[i], (Keys)((int)Keys.D1 + i));
        }

        Mesh grid = AddMesh(Shapes.Grid(12, 1.0f, new Color4(0.30f, 0.33f, 0.38f, 1.0f)));
        Mesh cube = AddMesh(Shapes.ShadedCube());
        Mesh cylinder = AddMesh(Shapes.ShadedCylinder(0.45f, 1.4f, 20));

        AddObject("podea", grid);

        // Peronul: sub cabina de jos.
        SceneObject platform = AddObject("peron", cube);
        platform.Transform.Position = new Vector3(0.0f, 0.15f, 0.0f);
        platform.Transform.Scale = new Vector3(3.5f, 0.3f, 2.0f);
        platform.Tint = new Color4(0.55f, 0.55f, 0.6f, 1.0f);

        // Cele patru picioare ale suportului (două de fiecare parte a roții), din butuc până în sol.
        foreach (float sx in new[] { -1.0f, 1.0f })
        {
            foreach (float sz in new[] { -0.9f, 0.9f })
            {
                Vector2 d = new Vector2(sx * 3.2f, -HubHeight);   // de la butuc la talpă
                SceneObject leg = AddObject("picior", cube);
                leg.Transform.Position = new Vector3(sx * 1.6f, HubHeight / 2.0f, sz);
                leg.Transform.Scale = new Vector3(d.Length, 0.2f, 0.2f);
                leg.Transform.Rotation = new Vector3(0.0f, 0.0f,
                    MathHelper.RadiansToDegrees(MathF.Atan2(d.Y, d.X)));
                leg.Tint = new Color4(0.7f, 0.7f, 0.75f, 1.0f);
            }
        }

        // Butucul: pivot (fără formă) care se rotește; toate piesele roții sunt copiii lui.
        _hub = AddObject("butuc", null);
        _hub.Transform.Position = new Vector3(0.0f, HubHeight, 0.0f);

        SceneObject axle = AddObject("axa", cylinder, _hub);
        axle.Transform.Rotation = new Vector3(90.0f, 0.0f, 0.0f);     // cilindrul are axa pe Y; o culcăm pe Z
        axle.Tint = new Color4(0.9f, 0.8f, 0.3f, 1.0f);

        float chord = 2.0f * Radius * MathF.Sin(MathF.PI / 16.0f) * 1.03f;   // lungimea unui segment de jantă
        foreach (float z in new[] { -0.55f, 0.55f })
        {
            // 4 diametre = 8 spițe
            for (int k = 0; k < 4; k++)
            {
                SceneObject spoke = AddObject("spiță", cube, _hub);
                spoke.Transform.Position = new Vector3(0.0f, 0.0f, z);
                spoke.Transform.Scale = new Vector3(2.0f * Radius, 0.1f, 0.1f);
                spoke.Transform.Rotation = new Vector3(0.0f, 0.0f, k * 45.0f);
                spoke.Tint = new Color4(0.85f, 0.85f, 0.9f, 1.0f);
            }

            // Janta: 16 segmente drepte, tangente la cerc.
            for (int s = 0; s < 16; s++)
            {
                float phi = MathHelper.DegreesToRadians(s * 22.5f);
                SceneObject rim = AddObject("jantă", cube, _hub);
                rim.Transform.Position = new Vector3(Radius * MathF.Cos(phi), Radius * MathF.Sin(phi), z);
                rim.Transform.Scale = new Vector3(chord, 0.14f, 0.14f);
                rim.Transform.Rotation = new Vector3(0.0f, 0.0f, s * 22.5f + 90.0f);
                rim.Tint = new Color4(0.95f, 0.95f, 1.0f, 1.0f);
            }
        }

        // Cabinele: cabina 0 pornește jos (-90°), apoi din 45° în 45°.
        // Pivotul cabinei stă pe jantă și se rotește INVERS față de roată (în Update);
        // cabina atârnă sub pivot. Scalarea se pune pe forme, nu pe pivoți.
        for (int i = 0; i < CabinCount; i++)
        {
            float theta = MathHelper.DegreesToRadians(-90.0f + i * 45.0f);

            SceneObject pivot = AddObject($"pivot cabina {i + 1}", null, _hub);
            pivot.Transform.Position = new Vector3(Radius * MathF.Cos(theta), Radius * MathF.Sin(theta), 0.0f);
            _cabinPivots[i] = pivot;

            SceneObject pin = AddObject("ax cabină", cube, pivot);
            pin.Transform.Scale = new Vector3(0.1f, 0.1f, 1.2f);
            pin.Tint = new Color4(0.85f, 0.85f, 0.9f, 1.0f);

            SceneObject hanger = AddObject("agățătoare", cube, pivot);
            hanger.Transform.Position = new Vector3(0.0f, -0.12f, 0.0f);
            hanger.Transform.Scale = new Vector3(0.06f, 0.25f, 0.06f);
            hanger.Tint = new Color4(0.85f, 0.85f, 0.9f, 1.0f);

            SceneObject cabin = AddObject($"cabina {i + 1}", cube, pivot);
            cabin.Transform.Position = new Vector3(0.0f, -0.55f, 0.0f);
            cabin.Transform.Scale = new Vector3(0.9f, 0.7f, 0.8f);
            cabin.Tint = ColorUtil.FromHsv(i / (float)CabinCount, 0.65f, 1.0f);
            _cabins[i] = cabin;
        }
    }

    public override void Update(float dt, Input input)
    {
        base.Update(dt, input);

        // 1. Viteza țintă: săgețile o schimbă continuu (viteză × dt); Space o aduce la 0.
        if (input.IsDown(SpeedUp))
        {
            CancelSnap();
            _targetSpeed += TargetRate * dt;
        }
        if (input.IsDown(SpeedDown))
        {
            CancelSnap();
            _targetSpeed -= TargetRate * dt;
        }
        _targetSpeed = Math.Clamp(_targetSpeed, -MaxSpeed, MaxSpeed);
        if (input.WasPressed(Stop))
        {
            _targetSpeed = 0.0f;
        }

        // 2. Tastele 1-8: aduc cabina aleasă jos, cu un Tween pe unghiul roții.
        for (int i = 0; i < CabinCount; i++)
        {
            if (input.WasPressed(CabinActions[i]))
            {
                StartSnap(i);
            }
        }

        // 3. Unghiul roții.
        if (_snapping)
        {
            _snap.Update(dt);
            _angle = _snap.Value.X;
            if (_snap.IsFinished)
            {
                _snapping = false;
                _angle = Wrap180(_angle);
            }
        }
        else
        {
            // Aceeași formulă dă același rezultat la orice număr de cadre pe secundă.
            _speed += (_targetSpeed - _speed) * (1.0f - MathF.Exp(-Smoothing * dt));
            _angle = Wrap180(_angle + _speed * dt);
        }

        // 4. Ierarhia: butucul se rotește cu +unghi, pivoții cabinelor cu -unghi (cabinele rămân verticale).
        _hub.Transform.Rotation = new Vector3(0.0f, 0.0f, _angle);
        foreach (SceneObject pivot in _cabinPivots)
        {
            pivot.Transform.Rotation = new Vector3(0.0f, 0.0f, -_angle);
        }
    }

    /// <summary>Cabina i ajunge jos când unghiul roții este -i·45° (mod 360); alegem drumul cel mai scurt (≤ 180°).</summary>
    private void StartSnap(int cabin)
    {
        float delta = Wrap180(-cabin * 45.0f - _angle);
        _speed = 0.0f;
        _targetSpeed = 0.0f;
        if (MathF.Abs(delta) < 0.01f)
        {
            ConsolePanel.PrintMessage($"cabina {cabin + 1} este deja la peron");
            return;
        }

        _snap.From = new Vector3(_angle, 0.0f, 0.0f);
        _snap.To = new Vector3(_angle + delta, 0.0f, 0.0f);
        _snap.Duration = MathF.Max(0.5f, MathF.Abs(delta) / SnapSpeed);
        _snap.Restart();
        _snapping = true;
        _snapCabin = cabin;
        ConsolePanel.PrintMessage($"cabina {cabin + 1} coboară la peron ({delta:F0}°)");
    }

    private void CancelSnap()
    {
        if (_snapping)
        {
            _angle = _snap.Value.X;
            _snapping = false;
        }
    }

    /// <summary>Aduce un unghi în intervalul (-180°, 180°].</summary>
    private static float Wrap180(float degrees)
    {
        degrees %= 360.0f;
        if (degrees > 180.0f) degrees -= 360.0f;
        if (degrees <= -180.0f) degrees += 360.0f;
        return degrees;
    }

    public override IEnumerable<string> Describe()
    {
        foreach (string line in base.Describe()) yield return line;

        // Verificare: înclinarea reală (în lume) a cabinelor trebuie să fie 0°.
        float maxTilt = 0.0f;
        foreach (SceneObject cabin in _cabins)
        {
            Vector3 right = cabin.WorldMatrix.Row0.Xyz;
            maxTilt = MathF.Max(maxTilt, MathF.Abs(MathHelper.RadiansToDegrees(MathF.Atan2(right.Y, right.X))));
        }

        string snap = _snapping ? $"Tween spre cabina {_snapCabin + 1}: {_snap.Progress:P0}" : "fără Tween activ";
        yield return $"Roata (C)      : unghi {_angle,7:F1}°   v = {_speed,6:F1}°/s   țintă {_targetSpeed,6:F1}°/s";
        yield return $"Peron          : cabina {BottomCabin + 1} jos   {snap}";
        yield return $"Cabine         : înclinare maximă în lume {maxTilt:F2}° (trebuie să fie 0)";
    }
}