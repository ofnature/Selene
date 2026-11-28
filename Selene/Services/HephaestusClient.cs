using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;
using Selene.Features.Missions;

namespace Selene.Services;

/// <summary>
/// What Selene asks of Hephaestus, the plugin that makes the crafts: is it there, is it busy, what does it
/// say of itself and of the gear - and, for a mission run, <c>CraftSelected</c> and
/// <c>RequestStopAfterRun</c>. <c>ChangeJob</c> and <c>Stop</c> come with the code that calls them.
/// Fail-open: an absent Hephaestus is <see cref="HephaestusStatus.Absent"/>, never a throw. Contract:
/// the header of <c>D:\Dev\Hephaestus\Hephaestus\Ipc\HephaestusIpc.cs</c>.
/// </summary>
public sealed class HephaestusClient
{
    private readonly ICallGateSubscriber<string> _version;
    private readonly ICallGateSubscriber<bool> _isBusy;
    private readonly ICallGateSubscriber<string> _queueStatusJson;
    private readonly ICallGateSubscriber<int, bool> _craftSelected;
    private readonly ICallGateSubscriber<uint, int, bool> _craftItem;
    private readonly ICallGateSubscriber<uint, bool> _changeJob;
    private readonly ICallGateSubscriber<bool> _requestStopAfterRun;
    private readonly ICallGateSubscriber<int, bool> _finishUnderGearGate;

    public HephaestusClient(IDalamudPluginInterface pluginInterface)
    {
        _version = pluginInterface.GetIpcSubscriber<string>("Hephaestus.GetVersion");
        _isBusy = pluginInterface.GetIpcSubscriber<bool>("Hephaestus.IsBusy");
        _queueStatusJson = pluginInterface.GetIpcSubscriber<string>("Hephaestus.GetQueueStatusJson");
        _craftSelected = pluginInterface.GetIpcSubscriber<int, bool>("Hephaestus.CraftSelected");
        _craftItem = pluginInterface.GetIpcSubscriber<uint, int, bool>("Hephaestus.CraftItem");
        _changeJob = pluginInterface.GetIpcSubscriber<uint, bool>("Hephaestus.ChangeJob");
        _requestStopAfterRun = pluginInterface.GetIpcSubscriber<bool>("Hephaestus.RequestStopAfterRun");
        _finishUnderGearGate = pluginInterface.GetIpcSubscriber<int, bool>("Hephaestus.FinishUnderGearGate");
    }

    /// <summary>What it answered last, or why it did not.</summary>
    public string Status { get; private set; } = "Idle — not asked yet.";

    /// <summary>The last thing Selene ASKED Hephaestus to do, and what came back.</summary>
    public string LastAction { get; private set; } = "Idle — nothing asked.";

    /// <summary>
    /// <c>Hephaestus.CraftSelected</c>: make <paramref name="amount"/> of the recipe selected in the open
    /// (Cosmic) crafting log. The answer is only a hint - the caller reads <c>IsBusy</c> for the verdict.
    /// </summary>
    public void CraftSelected(int amount)
    {
        try
        {
            LastAction = _craftSelected.InvokeFunc(amount)
                ? $"CraftSelected({amount}): began"
                : $"CraftSelected({amount}): refused — no log open, nothing selected, nothing can be made, or Hephaestus busy";
        }
        catch
        {
            LastAction = "CraftSelected: this Hephaestus has no such gate (an older build)";
        }
    }

    /// <summary>
    /// <c>Hephaestus.CraftItem</c>: make <paramref name="amount"/> of a recipe BY ITS ID - for a mission of
    /// several recipes, where Selene does not know which row of the Cosmic log is which. By Hephaestus's own
    /// notes it reaches a Cosmic mission's recipe (it opens the Cosmic log and picks the recipe from its list)
    /// and closes the log when done - NOT SEEN IN GAME there or here. The answer is only a hint.
    /// </summary>
    public void CraftItem(uint recipeId, int amount)
    {
        try
        {
            LastAction = _craftItem.InvokeFunc(recipeId, amount)
                ? $"CraftItem({recipeId}, {amount}): began"
                : $"CraftItem({recipeId}, {amount}): refused — unknown recipe, or Hephaestus busy";
        }
        catch
        {
            LastAction = "CraftItem: this Hephaestus has no such gate";
        }
    }

    /// <summary>
    /// <c>Hephaestus.ChangeJob</c>: put the character on a job - the careful change Hephaestus's queue makes
    /// (close the log, equip the saved gearset, watch the job change). Any job with a saved gearset, the
    /// gatherers too. The answer is only a hint: the job the character is on is the verdict. NOT SEEN IN GAME
    /// from Selene when written (2026-11-14).
    /// </summary>
    public void ChangeJob(uint classJobId)
    {
        try
        {
            LastAction = _changeJob.InvokeFunc(classJobId)
                ? $"ChangeJob({classJobId}): began, or already on it"
                : $"ChangeJob({classJobId}): refused — no gearset saved for the job, or Hephaestus busy";
        }
        catch
        {
            LastAction = "ChangeJob: this Hephaestus has no such gate (an older build)";
        }
    }

    /// <summary>
    /// <c>Hephaestus.FinishUnderGearGate</c>: the work just started may go on under Hephaestus's gear gate, down
    /// to <paramref name="floorPercent"/> (never under its own 5%) - so a mission whose gear crosses the gate
    /// part-way is finished, not cut short. For that work only: every start needs its own call. Asked right
    /// after a craft start, so it is ADDED to what <see cref="LastAction"/> says of the start. Fail-open: an
    /// older Hephaestus has no such gate, and its gate then holds as before. The status's
    /// <c>RunGearFloorPercent</c> is the verdict. NOT SEEN IN GAME when written (2026-11-15).
    /// </summary>
    public void FinishUnderGearGate(int floorPercent)
    {
        try
        {
            LastAction += _finishUnderGearGate.InvokeFunc(floorPercent)
                ? $" · FinishUnderGearGate({floorPercent}): taken"
                : $" · FinishUnderGearGate({floorPercent}): not taken — nothing in hand, or the gear is under the floor already";
        }
        catch
        {
            LastAction += " · FinishUnderGearGate: this Hephaestus has no such gate (an older build)";
        }
    }

    /// <summary><c>Hephaestus.RequestStopAfterRun</c>: finish the synthesis in hand, start nothing more, leave the stance.</summary>
    public void RequestStopAfterRun()
    {
        try
        {
            LastAction = _requestStopAfterRun.InvokeFunc()
                ? "RequestStopAfterRun: it will stop after the item in hand"
                : "RequestStopAfterRun: refused — Hephaestus was idle";
        }
        catch
        {
            LastAction = "RequestStopAfterRun: this Hephaestus has no such gate";
        }
    }

    public HephaestusStatus Read()
    {
        string version;
        try
        {
            version = _version.InvokeFunc();
        }
        catch
        {
            // The gate does not exist: Hephaestus is not loaded.
            Status = "Idle — Hephaestus is not loaded.";
            return HephaestusStatus.Absent;
        }

        try
        {
            var status = HephaestusStatus.Parse(_queueStatusJson.InvokeFunc(), _isBusy.InvokeFunc());
            Status = $"Hephaestus {version}: {(status.Busy ? "busy" : "idle")}"
                     + (status.ReportsGear ? $" · gear {status.GearConditionPercent}% (gate {status.GearGatePercent}%)" : " · does not report its gear gate (an older build)")
                     + (status.RunGearFloorPercent > 0 ? $" · this work down to {status.RunGearFloorPercent}% by request" : string.Empty)
                     + (status.RunHalt != "None" ? $" · halted: {status.RunHalt}" : string.Empty)
                     + (status.Status.Length > 0 ? $" · \"{status.Status}\"" : string.Empty);
            return status;
        }
        catch
        {
            Status = $"Hephaestus {version} is loaded but did not answer.";
            return HephaestusStatus.Absent with { Available = true, Status = "Hephaestus did not answer." };
        }
    }
}
