using System.Linq;
using System.Collections.Generic;
using TaleWorlds.Core;
using TaleWorlds.SaveSystem;

namespace Bannerlord.PartyAI.Domain.Models;

public class PartyComposition
{
    private static readonly FormationClass[] FormationTypes = 
    [
        FormationClass.Infantry,
        FormationClass.Ranged,
        FormationClass.Cavalry,
        FormationClass.HorseArcher
    ];

    [SaveableProperty(1)] public float Infantry { get; set; }
    [SaveableProperty(2)] public float Ranged { get; set; }
    [SaveableProperty(3)] public float Cavalry { get; set; }
    [SaveableProperty(4)] public float HorseArcher { get; set; }

    public PartyComposition(float infantry, float ranged, float cavalry, float horseArcher)
    {
        Infantry = infantry;
        Ranged = ranged;
        Cavalry = cavalry;
        HorseArcher = horseArcher;
    }

    public PartyComposition() : this(0, 0, 0, 0)
    {
    }

    // A null original can come from an old/corrupt save where the
    // deserialized Composition was null; fall back to the default mix
    // instead of throwing in the copy constructor.
    public PartyComposition(PartyComposition? original)
        : this(original?.Infantry ?? 0.35f, original?.Ranged ?? 0.30f, original?.Cavalry ?? 0.20f, original?.HorseArcher ?? 0.15f)
    {
    }

    internal int[] Percentages(FormationClass[]? allowed = null)
        => CompositionPercentages.Allocate(
            FormationTypes.Select(f => this[f]).ToArray(),
            FormationTypes.Select(f => allowed == null || allowed.Contains(f)).ToArray());

    // GetPartyComposition expresses counts as fractions of capacity. Reconstruct the
    // occupied non-hero roster before apportioning whole units, including rounding ties.
    internal Dictionary<FormationClass, int> MissingTroops(PartyComposition desired, int capacity)
    {
        int[] actual = FormationTypes.Select(f => (int)System.Math.Round(this[f] * capacity)).ToArray();
        int[] target = CompositionPercentages.Allocate(FormationTypes.Select(f => desired[f]).ToArray(),
            [true, true, true, true], actual.Sum());
        var missing = new Dictionary<FormationClass, int>();
        for (int i = 0; i < FormationTypes.Length; i++)
            missing[FormationTypes[i]] = target[i] - actual[i];
        return missing;
    }

    internal void NormalizeRatios()
    {
        // Older slider dialogs allowed partial or overallocated target ratios.
        // Leave valid fractional presets alone, including exact thirds.
        if (FormationTypes.All(f => this[f] >= 0f && this[f] <= 1f)
            && System.Math.Abs(GetTotal() - 1f) < 0.00001f) return;

        var percentages = Percentages();
        for (int i = 0; i < FormationTypes.Length; i++)
        {
            this[FormationTypes[i]] = percentages[i] / 100f;
        }
    }

    public void Scale(float scalar)
    {
        Infantry *= scalar;
        Ranged *= scalar;
        Cavalry *= scalar;
        HorseArcher *= scalar;
    }

    public void ApplyTemplate(PAICustomTemplate? template, out FormationClass[] formationTypes)
    {
        // UpgradeTargets is a deserialized TroopRoster and can be null
        // (or hold entries whose Character failed to resolve) on an
        // old/corrupt save; SyncData calls this on every loaded setting.
        if (template?.UpgradeTargets is null)
        {
            formationTypes = FormationTypes;
            return;
        }

        formationTypes = template.UpgradeTargets
            .GetTroopRoster()
            .Where(element => element.Character is not null)
            .Select(element => element.Character.DefaultFormationClass.FallbackClass())
                .Distinct()
                .ToArray();

        formationTypes = FormationTypes.Where(formationTypes.Contains).ToArray();
        if (formationTypes.Length == 0) formationTypes = FormationTypes;
        ClearUnusedFormations(formationTypes);
    }

    public float this[FormationClass i]
    {
        get
        {
            return i switch
            {
                FormationClass.Infantry => Infantry,
                FormationClass.Ranged => Ranged,
                FormationClass.Cavalry => Cavalry,
                FormationClass.HorseArcher => HorseArcher,
                _ => 0,
            };
        }
        set
        {
            switch (i)
            {
                case FormationClass.Infantry: Infantry = value; break;
                case FormationClass.Ranged: Ranged = value; break;
                case FormationClass.Cavalry: Cavalry = value; break;
                case FormationClass.HorseArcher: HorseArcher = value; break;
                default: break;
            }
        }
    }

    public float GetTotal()
    {
        return Infantry + Ranged + Cavalry + HorseArcher;
    }

    private void ClearUnusedFormations(FormationClass[]? templateTroopClasses)
    {
        if (templateTroopClasses is null || templateTroopClasses.Length == 0)
        {
            return;
        }

        foreach (FormationClass formation in FormationTypes)
        {
            if (!templateTroopClasses.Contains(formation))
            {
                this[formation] = 0;
            }
        }

        float total = GetTotal();
        if (total == 0)
        {
            float value = 1f / templateTroopClasses.Length;
            foreach (var formation in templateTroopClasses)
            {
                this[formation] = value;
            }
            return;
        }

        float scalar = 1f / total;
        Scale(scalar);
    }
}
