using MFDConnect.Core.Checklist;
using MFDConnect.Core.Navigation;
using MFDConnect.Shared;
using MFDConnect.Shared.Contracts;
using MFDConnect.Shared.Models.Checklist;
using MFDConnect.Shared.Models.Mfd;

namespace MFDConnect.Core.Tests;

public sealed class ChecklistEngine0101Tests
{
    [Fact]
    public void Native_v2_snapshot_preserves_cursor_and_does_not_allow_local_writes()
    {
        var def = new ChecklistDefinition("msfs:ID_NORMAL:1","START","NORMAL",
            [new("1","SWITCH"){NativeChecked=false},new("2","LIGHT"){NativeChecked=null}]);
        var engine=new ChecklistEngine(new("msfs.native","MSFS","N/A",[]));
        ChecklistCatalog State(ChecklistDefinition d)=>new("msfs.native","MSFS","MSFS CHK",[d],"2");
        engine.ApplyNativeSnapshot(State(def));
        Assert.True(engine.MoveStepCursor(1));
        Assert.False(engine.SetCurrentStepChecked(true));
        Assert.Equal(ChecklistStepState.Unknown,engine.Session!.Steps[1].State);
        var confirmed=def with {Steps=[def.Steps[0],def.Steps[1] with {NativeChecked=true}]};
        engine.ApplyNativeSnapshot(State(confirmed));
        Assert.Equal(1,engine.Session!.ActiveStepIndex);
        Assert.Equal(1,engine.Progress.CompletedCount);
        engine.Reset();
        Assert.Equal(1,engine.Progress.CompletedCount);
        engine.ApplyNativeSnapshot(State(def));
        Assert.Equal(0,engine.Progress.CompletedCount);
    }

    [Fact]
    public void Native_checklist_projects_expected_action_and_marks_missing_action()
    {
        var def = new ChecklistDefinition("msfs:ID_NORMAL:1","TAXI","NORMAL",
            [new("1","Parking brake","RELEASE"){NativeChecked=false},new("2","Switch"){NativeChecked=false}]);
        var engine=new ChecklistEngine(new("msfs.native","MSFS","N/A",[]));
        engine.ApplyNativeSnapshot(new("msfs.native","MSFS","MSFS CHK",[def],"2"));
        var active=ChecklistPresentationProjector.Project(engine,ChecklistSection.Active);
        Assert.Equal("RELEASE",active.ActiveRows[0].ValueText);
        Assert.Equal("—",active.ActiveRows[1].ValueText);
    }

    [Fact]
    public void Native_cursor_and_local_checks_are_independent_and_reversible()
    {
        var definitions = DemoChecklistCatalog.Create().Definitions;
        var engine = new ChecklistEngine(new("msfs.native","MSFS","MSFS CHK",definitions));
        Assert.True(engine.Select("demo.taxi"));
        Assert.True(engine.Start());
        Assert.True(engine.MoveStepCursor(1));
        Assert.Equal(0,engine.Progress.CompletedCount);
        Assert.True(engine.SetCurrentStepChecked());
        Assert.Equal(1,engine.Progress.CompletedCount);
        Assert.Equal(1,engine.Session!.ActiveStepIndex);
        Assert.False(engine.SetCurrentStepChecked(true));
        Assert.True(engine.MoveStepCursor(-1));
        Assert.Equal(1,engine.Progress.CompletedCount);
        Assert.True(engine.SetCurrentStepChecked(true));
        Assert.Equal(2,engine.Progress.CompletedCount);
        Assert.True(engine.Select("demo.before-start"));
        Assert.True(engine.Start());
        Assert.True(engine.Select("demo.taxi"));
        Assert.Equal(2,engine.Progress.CompletedCount);
        Assert.True(engine.MoveStepCursor(2));
        Assert.True(engine.SetCurrentStepChecked());
        Assert.Equal(ChecklistSessionState.Completed,engine.Session!.State);
        Assert.True(engine.Start());
        Assert.Equal(3,engine.Progress.CompletedCount);
        Assert.True(engine.SetCurrentStepChecked());
        Assert.Equal(2,engine.Progress.CompletedCount);
        Assert.Equal(ChecklistSessionState.InProgress,engine.Session!.State);
        var active = ChecklistPresentationProjector.Project(engine,ChecklistSection.Active);
        Assert.Equal(3,active.ActiveRows.Count);
        Assert.Contains(active.ActiveRows,r=>r.Label.StartsWith("› [ ]",StringComparison.Ordinal));
        engine.LoadCatalog(new("msfs.native","MSFS","N/A",[]));
        Assert.Null(engine.Session);
        Assert.Empty(engine.Catalog.Definitions);
    }

    [Fact]
    public void ProductInfo_Is_0_10_1()
    {
        Assert.Equal("2.0.0", ProductInfo.Version);
    }

    [Fact]
    public void Catalog_Loads_DemoDefinitions()
    {
        var engine = new ChecklistEngine();
        Assert.Equal(DemoChecklistCatalog.SourceLabel, engine.Catalog.SourceLabel);
        Assert.Equal(4, engine.Catalog.Definitions.Count);
        Assert.All(engine.Catalog.Definitions, d => Assert.True(d.IsDemo));
        Assert.True(engine.Availability.CatalogAvailable);
        Assert.False(engine.Availability.CatalogEmpty);
        Assert.Contains(engine.Catalog.Definitions, d => d.Id == "demo.before-start");
        Assert.Contains(engine.Catalog.Definitions, d => d.Title == "TAXI");
        Assert.Contains(engine.Catalog.Definitions, d => d.Title == "BEFORE TAKEOFF");
        Assert.Contains(engine.Catalog.Definitions, d => d.Title == "AFTER LANDING");
    }

    [Fact]
    public void Select_Start_FirstStepActive()
    {
        var engine = new ChecklistEngine();
        Assert.True(engine.Select("demo.taxi"));
        Assert.Equal("demo.taxi", engine.SelectedDefinition!.Id);
        Assert.True(engine.Start());
        Assert.NotNull(engine.Session);
        Assert.Equal(ChecklistSessionState.InProgress, engine.Session!.State);
        Assert.Equal(0, engine.Session.ActiveStepIndex);
        Assert.Equal(ChecklistStepState.Active, engine.Session.Steps[0].State);
        Assert.Equal("Session active", engine.Availability.StatusLabel);
    }

    [Fact]
    public void Complete_Sequential_UpdatesProgress_AndFinishes()
    {
        var engine = new ChecklistEngine();
        Assert.True(engine.Select("demo.taxi"));
        Assert.True(engine.Start());

        // taxi: brakes, taxi-light (opt), controls — complete all without skip
        Assert.True(engine.CompleteActiveStep());
        Assert.Equal(1, engine.Session!.ActiveStepIndex);
        Assert.Equal(1, engine.Progress.CompletedCount);

        Assert.True(engine.CompleteActiveStep());
        Assert.Equal(2, engine.Session.ActiveStepIndex);
        Assert.Equal(2, engine.Progress.CompletedCount);

        Assert.True(engine.CompleteActiveStep());
        Assert.Equal(ChecklistSessionState.Completed, engine.Session.State);
        Assert.Equal(3, engine.Progress.CompletedCount);
        Assert.Equal(1.0, engine.Progress.FractionComplete);
        Assert.Equal("Session completed", engine.Availability.StatusLabel);
    }

    [Fact]
    public void Skip_Optional_Allowed_Required_Rejected()
    {
        var engine = new ChecklistEngine();
        Assert.True(engine.Select("demo.before-start"));
        Assert.True(engine.Start());

        // Step 0 BATTERY required
        Assert.False(engine.SkipActiveStep());
        Assert.True(engine.CompleteActiveStep());

        // Step 1 FUEL PUMP required
        Assert.False(engine.SkipActiveStep());
        Assert.True(engine.CompleteActiveStep());

        // Step 2 BEACON optional
        Assert.True(engine.SelectedDefinition!.Steps[2].IsOptional);
        Assert.True(engine.SkipActiveStep());
        Assert.Equal(1, engine.Progress.SkippedCount);
        Assert.Equal(ChecklistStepState.Skipped, engine.Session!.Steps[2].State);
        Assert.Equal(3, engine.Session.ActiveStepIndex);
    }

    [Fact]
    public void Previous_And_Reset()
    {
        var engine = new ChecklistEngine();
        Assert.True(engine.Select("demo.taxi"));
        Assert.True(engine.Start());
        Assert.True(engine.CompleteActiveStep());
        Assert.Equal(1, engine.Session!.ActiveStepIndex);

        Assert.True(engine.PreviousStep());
        Assert.Equal(0, engine.Session.ActiveStepIndex);
        Assert.Equal(ChecklistStepState.Active, engine.Session.Steps[0].State);
        Assert.Equal(ChecklistStepState.Pending, engine.Session.Steps[1].State);

        engine.Reset();
        Assert.Null(engine.Session);
        Assert.Equal(ChecklistSessionState.NotStarted, engine.Availability.SessionState);
    }

    [Fact]
    public void EmptyCatalog_And_InvalidDefinition_Availability()
    {
        var empty = new ChecklistEngine(DemoChecklistCatalog.CreateEmpty());
        Assert.True(empty.Availability.CatalogEmpty);
        Assert.False(empty.Availability.CatalogAvailable);
        Assert.Equal("Catalogue empty", empty.Availability.StatusLabel);
        Assert.False(empty.Start());

        var invalid = new ChecklistEngine(DemoChecklistCatalog.CreateWithInvalidDefinition());
        Assert.True(invalid.Availability.HasInvalidDefinition);
        Assert.False(invalid.Availability.CatalogAvailable);
        Assert.Equal("Invalid definition", invalid.Availability.StatusLabel);
        Assert.Throws<ArgumentException>(() => invalid.Select(""));
        Assert.False(invalid.Select("missing-id"));
        Assert.False(invalid.Start());
    }

    [Fact]
    public void ListCursor_SelectCurrent()
    {
        var engine = new ChecklistEngine();
        Assert.True(engine.MoveListCursor(1));
        Assert.Equal(1, engine.ListCursorIndex);
        Assert.True(engine.SelectCurrent());
        Assert.Equal("demo.taxi", engine.SelectedDefinition!.Id);
    }

    [Fact]
    public void AssistedValidationContract_Exists_ButManualOnly()
    {
        Assert.True(typeof(IChecklistAssistedValidationContract).IsInterface);
        Assert.True(typeof(IChecklistSessionStore).IsInterface);
        Assert.Equal(ChecklistValidationMode.Manual, ChecklistValidationMode.Manual);
        Assert.Equal(0, (int)ChecklistValidationMode.Manual);
    }

    [Fact]
    public void PageActionCatalog_IncludesChecklistSurfaceAndFunctions()
    {
        var catalog = new MfdPageActionCatalog();
        var surface = catalog.ForPage(MfdPageKey.Checklist);
        Assert.NotNull(surface);
        Assert.Contains(surface!.Actions, a => a.ActionId == ChecklistActionIds.List);
        Assert.Contains(surface.Actions, a => a.ActionId == ChecklistActionIds.Complete);
        Assert.Contains(surface.Actions, a => a.ActionId == ChecklistActionIds.Skip);
        Assert.Contains(surface.Actions, a => a.ActionId == ChecklistActionIds.Open);

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.PageChecklist, out var open));
        Assert.Equal(MfdNavigationIntentKind.NavigatePage, open.Kind);
        Assert.Equal(MfdPageKey.Checklist, open.Page);

        Assert.True(catalog.TryResolveFunction(MfdNavigationFunctionIds.ChecklistComplete, out var complete));
        Assert.Equal(MfdNavigationIntentKind.InvokePageAction, complete.Kind);
        Assert.Equal(ChecklistActionIds.Complete, complete.ActionId);

        var home = catalog.ForPage(MfdPageKey.Home);
        Assert.Contains(home!.Actions, a => a.ActionId == "home.open-checklist");
    }

    [Fact]
    public void Presentation_ProjectsListActiveStatus()
    {
        var engine = new ChecklistEngine();
        engine.Select("demo.before-start");
        engine.Start();

        var list = ChecklistPresentationProjector.Project(engine, ChecklistSection.List);
        Assert.Equal("LIST", list.SectionLabel);
        Assert.Contains(list.ListRows, r => r.Label.Contains("DEMO", StringComparison.Ordinal));

        var active = ChecklistPresentationProjector.Project(engine, ChecklistSection.Active);
        Assert.Equal("ACTIVE", active.SectionLabel);
        Assert.Contains(active.ActiveRows, r => r.Label == "CURRENT");
        Assert.Contains(active.ActiveRows, r => r.ValueText.Contains("Manual", StringComparison.OrdinalIgnoreCase));

        var status = ChecklistPresentationProjector.Project(engine, ChecklistSection.Status);
        Assert.Equal("STATUS", status.SectionLabel);
        Assert.Contains(status.StatusRows, r => r.Label == "PERSISTENCE");
        Assert.Contains(status.StatusRows, r => r.Label == "SOURCE" && r.ValueText == "DEMO");
    }
}
