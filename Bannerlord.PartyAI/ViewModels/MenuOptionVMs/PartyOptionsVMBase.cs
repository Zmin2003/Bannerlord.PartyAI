using System;
using Bannerlord.PartyAI.Models;
using TaleWorlds.Library;

namespace Bannerlord.PartyAI.ViewModels.MenuOptionVMs;

/// <summary>
/// Shared accept/cancel flow for the party, caravan and garrison option dialogs.
/// Subclasses only implement how their controls are written back to settings;
/// closing the dialog is handled here so the three dialogs cannot drift apart.
/// The Prefab XML binds the Save/Cancel buttons to AcceptEditPartyOptions and
/// CancelEditPartyOptions by name; inherited public methods resolve the same way.
/// </summary>
public abstract class PartyOptionsVMBase : ViewModel
{
    protected PartyAiEntitySettings Settings { get; }

    private readonly Action _onClosePartyOptions;

    protected PartyOptionsVMBase(PartyAiEntitySettings settings, Action onClosePartyOptions)
    {
        Settings = settings;
        _onClosePartyOptions = onClosePartyOptions;
    }

    public void AcceptEditPartyOptions()
    {
        ApplyToSettings();
        _onClosePartyOptions?.Invoke();
    }

    public void CancelEditPartyOptions()
    {
        OnCancelEditPartyOptions();
        _onClosePartyOptions?.Invoke();
    }

    /// <summary>Writes the subclass's control values back into <see cref="Settings"/>.</summary>
    protected abstract void ApplyToSettings();

    /// <summary>Optional cleanup when the user cancels; the default is a no-op.</summary>
    protected virtual void OnCancelEditPartyOptions()
    {
    }
}
