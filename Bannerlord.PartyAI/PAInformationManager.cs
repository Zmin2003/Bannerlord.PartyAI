using Bannerlord.PartyAI.Domain.Models;
using Bannerlord.PartyAI.Models;
using Bannerlord.PartyAI.ViewModels;
using Bannerlord.PartyAI.ViewModels.MenuOptionVMs;
using System;
using System.Collections.Generic;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ScreenSystem;
using TaleWorlds.TwoDimension;

namespace Bannerlord.PartyAI;

internal class PAInformationManager : GlobalLayer
{
    private class PAInfoLayer : GlobalLayer
    {
        private readonly GauntletLayer _layer;
        private readonly List<SpriteCategory> _spriteCategories = new();
        private GauntletMovieIdentifier? _movie;
        private Action? _confirm;
        private Action? _cancel;
        private bool _hadFocus;
        internal bool IsOpen => _movie != null;


        internal PAInfoLayer(int order)
        {
            _layer = new GauntletLayer("PAInfoLayer", order, false);
            _layer.Input.RegisterHotKeyCategory(HotKeyManager.GetCategory("GenericPanelGameKeyCategory"));
            Layer = _layer;
            ScreenManager.AddGlobalLayer(this, isFocusable: true);
            ScreenManager.SetSuspendLayer(Layer, isSuspended: true);
        }

        internal void Show(string movie, ViewModel datasource, Action confirm, Action cancel)
        {
            _movie = _layer.LoadMovie(movie, datasource);
            _confirm = confirm;
            _cancel = cancel;
            _hadFocus = false;
            InformationManager.HideTooltip();
            SetLayerFocus(isFocused: true);
            GameStateManager.Current.RegisterActiveStateDisableRequest(this);
            MBCommon.PauseGameEngine();
        }

        internal void LoadSpriteCategories(string[] categories)
        {
            foreach (string cat in categories)
            {
                // A renamed or removed category must not keep the whole
                // panel from opening; skip it instead.
                if (cat is null
                    || !UIResourceManager.SpriteData.SpriteCategories.TryGetValue(cat, out SpriteCategory category)
                    || category is null)
                {
                    continue;
                }

                category.Load(UIResourceManager.ResourceContext, UIResourceManager.ResourceDepot);
                _spriteCategories.Add(category);
            }
        }

        internal void UnloadSpriteCategories()
        {
            foreach (SpriteCategory category in _spriteCategories)
            {
                category.Unload();
            }
            _spriteCategories.Clear();
        }
        internal void CloseQuery()
        {
            SetLayerFocus(isFocused: false);
            if (_movie != null)
            {
                _confirm = _cancel = null;
                _layer.ReleaseMovie(_movie);
                _movie = null;
                UnloadSpriteCategories();
                GameStateManager.Current?.UnregisterActiveStateDisableRequest(this);
                MBCommon.UnPauseGameEngine();
            }
        }

        private void SetLayerFocus(bool isFocused)
        {
            if (isFocused)
            {
                ScreenManager.SetSuspendLayer(Layer, isSuspended: false);
                Layer.IsFocusLayer = true;
                ScreenManager.TrySetFocus(Layer);
                Layer.InputRestrictions.SetInputRestrictions();
            }
            else
            {
                Layer.InputRestrictions.ResetInputRestrictions();
                ScreenManager.SetSuspendLayer(Layer, isSuspended: true);
                Layer.IsFocusLayer = false;
                ScreenManager.TryLoseFocus(Layer);
            }
        }

        protected override void OnEarlyTick(float dt)
        {
            base.OnEarlyTick(dt);
            // Never steal focus from a number picker, native inquiry or child
            // dialog. Skip the release frame that returned focus to this layer.
            if (_movie == null || ScreenManager.FocusedLayer != Layer || InformationManager.IsAnyInquiryActive())
            {
                _hadFocus = false;
                return;
            }
            if (!_hadFocus)
            {
                _hadFocus = true;
                return;
            }

            if (_layer.Input.IsHotKeyReleased("Exit"))
            {
                _cancel?.Invoke();
            }
            else if (_layer.Input.IsHotKeyReleased("Confirm"))
            {
                _confirm?.Invoke();
            }
        }
    }

    internal bool HasOpenQuery => _layer1.IsOpen || _layer2.IsOpen || _layer3.IsOpen;

    private readonly PAInfoLayer _layer1;
    private readonly PAInfoLayer _layer2;
    private readonly PAInfoLayer _layer3;

    public PAInformationManager()
    {
        _layer1 = new(4497);
        _layer2 = new(4498);
        _layer3 = new(4499);
    }

    public void ShowPartyCompositionInquiry(PartyAiEntitySettings settings, Action<PartyComposition> callback)
    {
        if (!CheckContext() || _layer3.IsOpen) { return; }
        var vm = new PartyAICompositionSlidersVM(settings, (PartyComposition comp) =>
        {
            _layer3.CloseQuery();
            callback?.Invoke(comp);
        });
        _layer3.Show("PartyAICompositionSliders", vm, vm.AcceptEditPartyComposition, vm.CancelEditPartyComposition);
    }

    public void ShowNumberPickerInquiry(int initialValue, int minValue, int maxValue, string title, string description, Action<int> callback, bool isPercentage = true)
    {
        if (!CheckContext() || _layer3.IsOpen) { return; }
        var vm = new PartyAINumberPickerVM(initialValue, minValue, maxValue, title, description, (int value) =>
        {
            _layer3.CloseQuery();
            callback?.Invoke(value);
        }, isPercentage);
        _layer3.Show("PartyAINumberPicker", vm, vm.Accept, vm.Cancel);
    }

    public void ShowModOptionsInquiry(Action callback)
    {
        if (!CheckContext() || _layer1.IsOpen) { return; }
        var vm = new PartyAIModOptionsVM(() =>
        {
            _layer1.CloseQuery();
            callback?.Invoke();
        });
        _layer1.Show("PartyAIModOptions", vm, vm.AcceptEditModOptions, vm.CancelEditModOptions);
    }

    public void ShowPartyOptionsInquiry(PartyAiEntitySettings settings, Action callback)
    {
        if (!CheckContext() || _layer2.IsOpen) { return; }
        var vm = new PartyAIPartyOptionsVM(settings, () =>
        {
            _layer2.CloseQuery();
            callback?.Invoke();
        });
        _layer2.Show("PartyAIPartyOptions", vm, vm.AcceptEditPartyOptions, vm.CancelEditPartyOptions);
    }

    public void ShowCaravanOptionsInquiry(PartyAiEntitySettings settings, Action callback)
    {
        if (!CheckContext() || _layer2.IsOpen) { return; }
        var vm = new PartyAICaravanOptionsVM(settings, () =>
        {
            _layer2.CloseQuery();
            callback?.Invoke();
        });
        _layer2.Show("PartyAICaravanOptions", vm, vm.AcceptEditPartyOptions, vm.CancelEditPartyOptions);
    }

    public void ShowGarrisonOptionsInquiry(PartyAiEntitySettings settings, Action callback)
    {
        if (!CheckContext() || _layer2.IsOpen) { return; }
        var vm = new PartyAIGarrisonOptionsVM(settings, () =>
        {
            _layer2.CloseQuery();
            callback?.Invoke();
        });
        _layer2.Show("PartyAIGarrisonOptions", vm, vm.AcceptEditPartyOptions, vm.CancelEditPartyOptions);
    }

    public void ShowOrderQueueInquiry(PartyAiEntitySettings settings, Action callback)
    {
        if (!CheckContext() || _layer1.IsOpen) { return; }
        _layer1.LoadSpriteCategories(new[] { "ui_partyscreen" });
        var vm = new PartyAIOrderQueueVM(settings, () =>
        {
            _layer1.CloseQuery();
            callback?.Invoke();
        });
        _layer1.Show("PartyAIOrderQueue", vm, vm.DoneOrderQueue, vm.DoneOrderQueue);
    }

    public void ShowDefaultSettingsInquiry()
    {
        if (!CheckContext() || _layer1.IsOpen) { return; }
        var vm = new PartyAIDefaultSettingsVM(() =>
        {
            _layer1.CloseQuery();
        });
        _layer1.Show("PartyAIDefaultSettings", vm, vm.AcceptEditDefaultSettings, vm.CancelEditDefaultSettings);
    }

    private bool CheckContext()
    {
        if (Campaign.Current == null)
        {
            InformationManager.ShowInquiry(new InquiryData(
              new TextObject("{=oZrVNUOk}Error").ToString(),
              new TextObject("{=PAI0m3MyqBm}You must load a save game to use this menu.").ToString(),
              true, false, new TextObject("{=Y94H6XnK}Accept").ToString(), string.Empty,
              () => { }, null)
            );
            return false;
        }
        if (Mission.Current != null) { return false; }
        return true;
    }
}
