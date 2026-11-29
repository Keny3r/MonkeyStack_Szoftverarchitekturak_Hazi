namespace ConfigurationEngine.View.Tabs;

using System.Collections.ObjectModel;

/// <summary>
/// Az „Akciók” fül (docs/configuration_engine/actions_view.md): akciónként egy fix sor a bekapcsolással és a
/// gyakorisággal. Akciót hozzáadni vagy törölni nem lehet (a fázisok animációi nem itt szerkeszthetők). A módosítások
/// Mentéskor tárolódnak, és a Karakter újraindítás nélkül megkapja őket.
/// </summary>
public sealed class ActionsTabViewModel : TabViewModel
{
    public ActionsTabViewModel(ConfigurationWindowViewModel owner)
        : base(owner)
    {
        ResetDefaultsCommand = new RelayCommand(ResetDefaults, () => Rows.Count > 0);
    }

    public override int TabIndex => ConfigurationWindowViewModel.ActionsTabIndex;

    /// <summary>Az akciók sorai, a konfiguráció sorrendjében.</summary>
    public ObservableCollection<ActionRowViewModel> Rows { get; } = [];

    /// <summary>„Alapértékek visszaállítása”: a szállított akciók gyakorisága és időtartamai (a bekapcsolás marad).</summary>
    public RelayCommand ResetDefaultsCommand { get; }

    protected override IEnumerable<EditableItemViewModel> Items => Rows;

    protected override void Rebuild(DataReloadReason reason)
    {
        Rows.Clear();
        if (Owner.Data is { } data)
        {
            for (var i = 0; i < data.CharacterActions.Count; i++)
            {
                Rows.Add(new ActionRowViewModel(Owner, data.CharacterActions[i], i));
            }
        }

        ResetDefaultsCommand.RaiseCanExecuteChanged();
    }

    private void ResetDefaults()
    {
        var changed = false;
        foreach (var row in Rows)
        {
            changed |= row.ResetToDefaults();
        }

        if (changed)
        {
            Owner.NotifyEdited();
        }
    }
}
