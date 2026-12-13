using Bannerlord.PartyAI.Domain;
using Bannerlord.PartyAI.Domain.Models;
using Bannerlord.PartyAI.Models;
using Bannerlord.PartyAI.ViewModels.Components;
using System;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Bannerlord.PartyAI.ViewModels;

public class PartyAICompositionSlidersVM : ViewModel
{
    private readonly CompositionSliderRowVM[] _rows;
    private int[] _percentages;
    private int[] _dragStart;
    private int _changedIndex = -1;

    private readonly Action<PartyComposition> _onSavePartyComposition;
    private readonly PartyAiEntitySettings _settings;

    public PartyAICompositionSlidersVM(PartyAiEntitySettings settings, Action<PartyComposition> callback)
    {
        SlidersTitleText = new TextObject("{=PAgaRahFHeV}Edit Party Composition").ToString();

        _settings = settings;
        _onSavePartyComposition = callback;

        PartyComposition composition = new PartyComposition(settings.Composition);
        composition.ApplyTemplate(settings.PartyTemplate, out var formationTypes);
        _percentages = _dragStart = composition.Percentages(formationTypes);

        InfantrySliderVm = new CompositionSliderRowVM(
            _percentages[0],
            formationTypes.Contains(FormationClass.Infantry),
            @"General\TroopTypeIcons\icon_troop_type_infantry");
        RangedSliderVm = new CompositionSliderRowVM(
            _percentages[1],
            formationTypes.Contains(FormationClass.Ranged),
            @"General\TroopTypeIcons\icon_troop_type_bow");
        CavalrySliderVm = new CompositionSliderRowVM(
            _percentages[2],
            formationTypes.Contains(FormationClass.Cavalry),
            @"General\TroopTypeIcons\icon_troop_type_cavalry");
        HorseArcherSliderVm = new CompositionSliderRowVM(
            _percentages[3],
            formationTypes.Contains(FormationClass.HorseArcher),
            @"General\TroopTypeIcons\icon_troop_type_horse_archer");

        _rows = [InfantrySliderVm, RangedSliderVm, CavalrySliderVm, HorseArcherSliderVm];
        foreach (var row in _rows)
        {
            row.UserChangedValue += HandleUserChangedValue;
            row.LockChanged += () => _changedIndex = -1;
        }

        RefreshValues();
    }

    [DataSourceProperty]
    public string AcceptText => new TextObject("{=bV75iwKa}Save").ToString();

    [DataSourceProperty]
    public string CancelText => GameTexts.FindText("str_cancel").ToString();

    [DataSourceProperty]
    public string SlidersTitleText { get; set; }

    [DataSourceProperty] public CompositionSliderRowVM InfantrySliderVm { get; }
    [DataSourceProperty] public CompositionSliderRowVM RangedSliderVm { get; }
    [DataSourceProperty] public CompositionSliderRowVM CavalrySliderVm { get; }
    [DataSourceProperty] public CompositionSliderRowVM HorseArcherSliderVm { get; }

    public void AcceptEditPartyComposition()
    {
        PartyComposition composition = new()
        {
            Infantry = InfantrySliderVm.Value,
            Ranged = RangedSliderVm.Value,
            Cavalry = CavalrySliderVm.Value,
            HorseArcher = HorseArcherSliderVm.Value
        };
        composition.Scale(0.01f);

        _onSavePartyComposition?.Invoke(composition);
    }

    public void CancelEditPartyComposition()
    {
        _onSavePartyComposition?.Invoke(new PartyComposition(_settings.Composition));
    }

    [DataSourceProperty] public string RatioHint => new TextObject("{=PAI_RATIO_HINT}Lock a ratio to keep it fixed. Other ratios adjust to total 100%.").ToString();

    private void HandleUserChangedValue(CompositionSliderRowVM sender)
    {
        int index = Array.IndexOf(_rows, sender);
        if (index < 0) return;
        if (index != _changedIndex)
        {
            // Keep the original weights throughout a drag. Rounding every
            // single step would gradually drain the same formation.
            _changedIndex = index;
            _dragStart = _percentages;
        }

        _percentages = CompositionPercentages.Adjust(_dragStart, _rows.Select(r => r.IsLocked).ToArray(), index, sender.Value);
        for (int i = 0; i < _rows.Length; i++)
        {
            _rows[i].SetValueSilently(_percentages[i]);
        }
    }
}
