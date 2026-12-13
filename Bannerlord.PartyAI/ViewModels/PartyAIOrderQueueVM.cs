using Bannerlord.PartyAI.Domain.Models;
using Bannerlord.PartyAI.Models;
using Bannerlord.PartyAI.ViewModels.Components;
using Bannerlord.PartyAI.ViewModels.Dialogs;
using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Bannerlord.PartyAI.ViewModels;

public class PartyAIOrderQueueVM : ViewModel
{
    private readonly PartyAiEntitySettings _settings;
    private MBBindingList<PartyAIOrderItemVM> _orderList = null!;
    private readonly Action _callback;

    public PartyAIOrderQueueVM(PartyAiEntitySettings settings, Action callback)
    {
        _settings = settings;
        _callback = callback;
        TitleText = _settings.Hero is Hero hero
            ? new TextObject("{=PAI4eHNvDEM}Order Queue for {HERO}'s party")
                .SetTextVariable("HERO", hero.Name)
                .ToString()
            : new TextObject("{=PAI_ORDER_QUEUE}Order Queue").ToString();
        OrderList = new MBBindingList<PartyAIOrderItemVM>();

        RefreshOrderQueue();
        RefreshValues();
    }

    [DataSourceProperty]
    public MBBindingList<PartyAIOrderItemVM> OrderList
    {
        get
        {
            return _orderList;
        }
        set
        {
            if (value != _orderList)
            {
                _orderList = value;
                OnPropertyChangedWithValue(value, "OrderList");
            }
        }
    }

    [DataSourceProperty] public string AcceptText => GameTexts.FindText("str_done").ToString();

    [DataSourceProperty] public string TitleText { get; private set; }
    [DataSourceProperty] public string AddOrderText => new TextObject("{=PAI9PHY91SP}Add Order").ToString();
    [DataSourceProperty] public string ClearQueueText => new TextObject("{=PAIl7GEAaaD}Clear Queue").ToString();

    [DataSourceProperty] public bool CanClearQueue => _settings.HasActiveOrder && !_settings.Order.IsFallback;
    [DataSourceProperty] public string FallbackText => _settings.FallbackOrder is { Behavior: not PartyAiOrderType.None } fallback
        ? new TextObject("{=PAI_FALLBACK_LINE}When idle • {ORDER}").SetTextVariable("ORDER", OrderVerbalizer.GetCommandText(fallback)).ToString()
        : string.Empty;

    private void RefreshOrderQueue()
    {
        OrderList.Clear();
        if (CanClearQueue && _settings.Order != null)
        {
            OrderList.Add(new(_settings.Order, _settings, RefreshOrderQueue));
            foreach (PartyAiOrder order in _settings.OrderQueue)
            {
                OrderList.Add(new(order, _settings, RefreshOrderQueue));
            }
        }
        else
        {
            OrderList.Add(new(new(PartyAiOrderType.None), _settings, RefreshOrderQueue));
        }
        OnPropertyChanged(nameof(CanClearQueue));
        OnPropertyChanged(nameof(OrderList));
    }

    public void AddOrder() => CreateOrder.Show(_settings.Hero, order =>
    {
        _settings.Enqueue(order);
        RefreshOrderQueue();
    }, _settings.AllowRecruitment, _settings.AllowSieging);

    public void ClearQueue()
    {
        if (!CanClearQueue) return;
        string title = new TextObject("{=PAI_CLEAR_CONFIRM}Clear the current order and all queued orders?").ToString();
        InformationManager.ShowInquiry(new(title, FallbackText, true, true, GameTexts.FindText("str_yes").ToString(), GameTexts.FindText("str_cancel").ToString(), () =>
        {
            _settings.ClearAllOrders();
            RefreshOrderQueue();
        }, null));
    }

    public void DoneOrderQueue()
    {
        _callback?.Invoke();
    }
}
