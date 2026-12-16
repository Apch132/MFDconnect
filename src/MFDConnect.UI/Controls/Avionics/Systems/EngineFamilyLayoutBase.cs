using MFDConnect.Shared.Models.Mfd;
using Microsoft.UI.Xaml.Controls;

namespace MFDConnect.UI.Controls.Avionics.Systems;

/// <summary>
/// Base for the four frozen ENGINE family layouts (016.7.1C).
/// <para>
/// Each layout owns one full-bleed 768 × 768 <see cref="Canvas"/> and composes its scene from
/// <see cref="EngineScenePart"/> instances at coordinates measured on its frozen wireframe.
/// Geometry is built once in the constructor; <see cref="Advance"/> only mutates transforms,
/// opacities and sizes, so a frame costs no allocation.
/// </para>
/// <para>
/// Layouts read the projected <see cref="EngineSystemsPresentation"/> only. They never reach for
/// telemetry, never derive limits, and never substitute a zero for a missing value.
/// </para>
/// </summary>
internal abstract class EngineFamilyLayoutBase : UserControl
{
    private readonly List<EngineScenePart> _parts = [];

    protected EngineFamilyLayoutBase()
    {
        Scene = new Canvas
        {
            Width = EngineSceneKit.Canvas,
            Height = EngineSceneKit.Canvas,
        };
        Width = EngineSceneKit.Canvas;
        Height = EngineSceneKit.Canvas;
        Content = Scene;
    }

    /// <summary>The full-bleed scene canvas. No ScrollViewer, no card, no page margin.</summary>
    protected Canvas Scene { get; }

    /// <summary>Family this layout renders.</summary>
    public abstract PropulsionFamily Family { get; }

    /// <summary>Number of animated parts registered — test seam for composition coverage.</summary>
    public int PartCount => _parts.Count;

    /// <summary>Binds the layout to a freshly projected presentation.</summary>
    public abstract void Apply(EngineSystemsPresentation presentation);

    /// <summary>Optional engine-selection callback (multi-engine layouts).</summary>
    public virtual void SetSelectHandler(Action<int> handler)
    {
    }

    /// <summary>Advances every registered part by the elapsed frame time.</summary>
    public void Advance(double dtSeconds)
    {
        for (var i = 0; i < _parts.Count; i++)
        {
            _parts[i].Advance(dtSeconds);
        }
    }

    /// <summary>Returns every registered part to its powered-down state (aircraft change).</summary>
    public void ResetVisual()
    {
        for (var i = 0; i < _parts.Count; i++)
        {
            _parts[i].ResetVisual();
        }
    }

    /// <summary>Registers a part so it participates in the frame loop.</summary>
    protected T Register<T>(T part)
        where T : EngineScenePart
    {
        _parts.Add(part);
        return part;
    }
}
