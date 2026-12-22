using MFDConnect.Core.Navigation;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Mfd;
using Position = MFDConnect.Shared.Models.Hardware.SwitchLogicalPosition;

namespace MFDConnect.Core.Tests;

public sealed class CivilSelectorTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    public void Dispose() => File.Delete(_file);

    [Fact]
    public void IndependentRestoresEachDisplayAtNeutral()
    {
        var settings = new CivilSettings(_file);
        var pair = new Pair();
        Assert.False(settings.Synchronized);
        settings.Observe("L", Position.Position1, false, pair);
        settings.Observe("L", Position.Position2, false, pair);
        settings.Observe("L", Position.Unknown, false, pair);
        settings.Observe("L", Position.Position1, false, pair);
        Assert.Equal(1, pair.Left.Returns);
        Assert.False(pair.Right.Civil);
        var restored = new CivilSettings(_file);
        var next = new Pair();
        restored.Observe("L", Position.Position2, true, next);
        restored.Observe("R", Position.Position2, true, next);
        Assert.True(next.Left.Civil);
        Assert.False(next.Right.Civil);
    }

    [Fact]
    public void SynchronizationSurvivesPeerReconnectAndNeutral()
    {
        var settings = new CivilSettings(_file);
        Assert.True(settings.Configure(true));
        var pair = new Pair();
        settings.Observe("L", Position.Position1, false, pair);
        settings.Observe("R", Position.Position3, true, pair);
        settings.Observe("R", Position.Position2, false, pair);
        Assert.True(pair.Left.Civil && pair.Right.Civil);
        var restored = new CivilSettings(_file);
        Assert.True(restored.Synchronized);
        var next = new Pair();
        restored.Observe("R", Position.Position2, true, next);
        Assert.True(next.Left.Civil && next.Right.Civil);
        restored.Observe("R", Position.Position3, false, next);
        Assert.False(next.Left.Civil || next.Right.Civil);
        Assert.Equal(2, next.Left.Returns);
        Assert.Equal(2, next.Right.Returns);
    }

    [Fact]
    public void BrokenFileFallsBackToIndependentMil()
    {
        File.WriteAllText(_file, "{");
        var settings = new CivilSettings(_file);
        var pair = new Pair();
        settings.Observe("L", Position.Position2, true, pair);
        Assert.False(pair.Left.Civil);
        Assert.False(settings.Synchronized);
    }

    private sealed class Pair : IMfdNavigationEndpointRegistry
    {
        public Panel Left { get; } = new();
        public Panel Right { get; } = new();
        public IReadOnlyList<string> RegisteredInstanceIds => ["L", "R"];
        public bool TryGet(string id, out IMfdNavigationService navigation)
        {
            navigation = id == "L" ? Left : Right;
            return id is "L" or "R";
        }
        public void Register(string id, IMfdNavigationService navigation) => throw new NotSupportedException();
        public void Unregister(string id, IMfdNavigationService navigation) => throw new NotSupportedException();
    }

    private sealed class Panel : ICivilEndpoint, IMfdNavigationService
    {
        private readonly CivilModeState _state = new();
        public bool Civil => _state.Active;
        public int Returns { get; private set; }
            public event Action? ModeChanged;
                public void SelectPosition(Position position)
        {
            if (!_state.Select(position)) return;
            ModeChanged?.Invoke();
            GoHome();
        }
        public MfdPageKey CurrentPage => MfdPageKey.Home;
        public MfdPageFamily CurrentFamily => default;
        public bool CanGoBack => false;
        public IReadOnlyList<MfdPageDescriptor> Catalog => [];
        public event EventHandler? Navigated;
        public event EventHandler<string>? PageActionInvoked;
        public IMfdContextualActionEngine ContextualActions => throw new NotSupportedException();
        public bool Navigate(MfdPageKey page) => false;
        public void GoHome() { Returns++; Navigated?.Invoke(this, EventArgs.Empty); }
        public bool GoBack() => false;
        public bool InvokePageAction(string id) { PageActionInvoked?.Invoke(this, id); return true; }
        public void AttachWorkspace(object host) => throw new NotSupportedException();
    }
}
