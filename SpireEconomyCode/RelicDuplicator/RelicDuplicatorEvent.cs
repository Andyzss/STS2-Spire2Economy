using BaseLib.Abstracts;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Runs;

namespace SpireEconomy.SpireEconomyCode.RelicDuplicator;

public sealed class RelicDuplicatorEvent : CustomEventModel
{
    private static readonly System.Reflection.MethodInfo InitialPortraitPathGetter =
        AccessTools.PropertyGetter(typeof(EventModel), "InitialPortraitPath");

    private RelicModel? _sacrifice;
    private RelicModel? _target;
    private int _sacrificePageIndex;
    private int _targetPageIndex;
    private bool _completed;

    public override bool IsShared => false;
    public override bool IsDeterministic => true;

    // Temporary v0.1 presentation: reuse the vanilla Relic Trader portrait until original art lands.
    public override string? CustomInitialPortraitPath =>
        InitialPortraitPathGetter.Invoke(ModelDb.Event<RelicTrader>(), null) as string;

    // Natural insertion is handled by the configured economy-event selection patch.
    // Keeping this false prevents BaseLib from also adding an unweighted pool entry.
    public override bool IsAllowed(IRunState runState) => false;

    internal static bool CanNaturallyAppear(IRunState runState) =>
        runState.Players.Count > 0 &&
        runState.Players.All(RelicDuplicatorRules.HasEligiblePair);

    protected override IReadOnlyList<EventOption> GenerateInitialOptions() => BuildInitialOptions();

    private IReadOnlyList<EventOption> BuildInitialOptions()
    {
        if (Owner is null)
            return [LockedOption("NO_ELIGIBLE"), LeaveOption()];

        IReadOnlyList<RelicModel> candidates = RelicDuplicatorRules.GetSacrificeCandidates(Owner);
        if (candidates.Count == 0)
            return [LockedOption("NO_ELIGIBLE"), LeaveOption()];

        _sacrificePageIndex = RelicSelectionPagination.ClampPageIndex(
            _sacrificePageIndex,
            candidates.Count);
        int pageCount = RelicSelectionPagination.GetPageCount(candidates.Count);
        List<EventOption> options = [Option(ChooseSacrifice)];
        AddPaginationOptions(
            options,
            _sacrificePageIndex,
            pageCount,
            PreviousSacrificePage,
            NextSacrificePage);
        options.Add(LeaveOption());
        return options;
    }

    private async Task ChooseSacrifice()
    {
        if (_completed || IsFinished || Owner is null)
            return;

        IReadOnlyList<RelicModel> candidates = RelicDuplicatorRules.GetSacrificeCandidates(Owner);
        if (candidates.Count == 0)
        {
            ShowInitialState();
            return;
        }

        _sacrificePageIndex = RelicSelectionPagination.ClampPageIndex(
            _sacrificePageIndex,
            candidates.Count);
        IReadOnlyList<RelicModel> page = RelicSelectionPagination.GetPage(
            candidates,
            _sacrificePageIndex);
        RelicModel? selected = await RelicSelectCmd.FromChooseARelicScreen(Owner, page);
        if (selected is null)
        {
            ShowInitialState(resetPage: false);
            return;
        }

        if (!RelicDuplicatorRules.CanBeSacrificed(Owner, selected))
        {
            ShowFailureState();
            return;
        }

        _sacrifice = selected;
        _target = null;
        _targetPageIndex = 0;
        ShowTargetState();
    }

    private async Task ChooseTarget()
    {
        if (_completed || IsFinished || Owner is null || _sacrifice is null)
            return;

        IReadOnlyList<RelicModel> candidates =
            RelicDuplicatorRules.GetDuplicateTargets(Owner, _sacrifice);
        if (candidates.Count == 0)
        {
            ShowInitialState();
            return;
        }

        _targetPageIndex = RelicSelectionPagination.ClampPageIndex(
            _targetPageIndex,
            candidates.Count);
        IReadOnlyList<RelicModel> page = RelicSelectionPagination.GetPage(
            candidates,
            _targetPageIndex);
        RelicModel? selected = await RelicSelectCmd.FromChooseARelicScreen(Owner, page);
        if (selected is null)
        {
            ShowTargetState();
            return;
        }

        if (!RelicDuplicatorRules.CanBeDuplicated(Owner, selected) ||
            ReferenceEquals(selected, _sacrifice))
        {
            ShowFailureState();
            return;
        }

        _target = selected;
        ShowConfirmState();
    }

    private async Task Confirm()
    {
        if (_completed || IsFinished || Owner is null || _sacrifice is null || _target is null)
            return;

        bool succeeded;
        try
        {
            succeeded = await RelicDuplicatorService.TryDuplicate(Owner, _sacrifice, _target);
        }
        catch (Exception exception)
        {
            MainFile.Logger.Error($"Relic Duplicator confirmation failed: {exception}");
            succeeded = false;
        }

        if (!succeeded)
        {
            ShowFailureState();
            return;
        }

        _completed = true;
        SetEventFinished(PageDescription("SUCCESS"));
    }

    private Task BackToInitial()
    {
        ShowInitialState(resetPage: false);
        return Task.CompletedTask;
    }

    private Task BackToTarget()
    {
        ShowTargetState();
        return Task.CompletedTask;
    }

    private Task Retry()
    {
        ShowInitialState();
        return Task.CompletedTask;
    }

    private Task PreviousSacrificePage()
    {
        _sacrificePageIndex--;
        ShowInitialState(resetPage: false);
        return Task.CompletedTask;
    }

    private Task NextSacrificePage()
    {
        _sacrificePageIndex++;
        ShowInitialState(resetPage: false);
        return Task.CompletedTask;
    }

    private Task PreviousTargetPage()
    {
        _targetPageIndex--;
        ShowTargetState();
        return Task.CompletedTask;
    }

    private Task NextTargetPage()
    {
        _targetPageIndex++;
        ShowTargetState();
        return Task.CompletedTask;
    }

    private Task Leave()
    {
        if (!IsFinished)
            SetEventFinished(PageDescription("LEAVE"));
        return Task.CompletedTask;
    }

    private void ShowInitialState(bool resetPage = true)
    {
        _sacrifice = null;
        _target = null;
        _targetPageIndex = 0;
        if (resetPage)
            _sacrificePageIndex = 0;
        SetEventState(PageDescription("INITIAL"), BuildInitialOptions());
    }

    private void ShowTargetState()
    {
        if (Owner is null || _sacrifice is null ||
            !RelicDuplicatorRules.CanBeSacrificed(Owner, _sacrifice))
        {
            ShowInitialState();
            return;
        }

        IReadOnlyList<RelicModel> candidates =
            RelicDuplicatorRules.GetDuplicateTargets(Owner, _sacrifice);
        if (candidates.Count == 0)
        {
            ShowInitialState(resetPage: false);
            return;
        }

        _targetPageIndex = RelicSelectionPagination.ClampPageIndex(
            _targetPageIndex,
            candidates.Count);
        int pageCount = RelicSelectionPagination.GetPageCount(candidates.Count);
        List<EventOption> options = [Option(ChooseTarget, "TARGET", _sacrifice.HoverTip)];
        AddPaginationOptions(
            options,
            _targetPageIndex,
            pageCount,
            PreviousTargetPage,
            NextTargetPage);
        options.Add(Option(BackToInitial, "TARGET"));
        options.Add(LeaveOption());
        SetEventState(PageDescription("TARGET"), options);
    }

    private void ShowConfirmState()
    {
        if (_sacrifice is null || _target is null)
        {
            ShowInitialState();
            return;
        }

        IHoverTip[] selectedRelics = [_sacrifice.HoverTip, _target.HoverTip];
        SetEventState(PageDescription("CONFIRM"),
        [
            Option(Confirm, selectedRelics, "CONFIRM"),
            Option(BackToTarget, "CONFIRM"),
            LeaveOption()
        ]);
    }

    private void ShowFailureState()
    {
        _sacrifice = null;
        _target = null;
        _sacrificePageIndex = 0;
        _targetPageIndex = 0;
        SetEventState(PageDescription("FAILURE"), [Option(Retry, "FAILURE"), LeaveOption()]);
    }

    private void AddPaginationOptions(
        ICollection<EventOption> options,
        int pageIndex,
        int pageCount,
        Func<Task> previous,
        Func<Task> next)
    {
        if (pageIndex > 0)
            options.Add(PaginationOption(previous, "PREVIOUS"));
        if (pageIndex + 1 < pageCount)
            options.Add(PaginationOption(next, "NEXT"));
    }

    private EventOption PaginationOption(Func<Task> action, string key) => Option(
        action,
        L10NLookup($"{Id.Entry}.pagination.{key}.title"),
        L10NLookup($"{Id.Entry}.pagination.{key}.description"));

    private EventOption LeaveOption() => Option(
        Leave,
        L10NLookup($"{Id.Entry}.pages.INITIAL.options.LEAVE.title"),
        L10NLookup($"{Id.Entry}.pages.INITIAL.options.LEAVE.description"));
}
