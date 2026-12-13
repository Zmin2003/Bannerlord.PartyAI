using Bannerlord.PartyAI.Domain.Models;
using Bannerlord.PartyAI.Models;
using System;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Bannerlord.PartyAI.ViewModels.Components;

public class PartyAIOrderItemVM : ViewModel
{
    private readonly PartyAiOrder _order;
    private readonly PartyAiEntitySettings _settings;
    private readonly Action _refreshCallback;

    public PartyAIOrderItemVM(PartyAiOrder order, PartyAiEntitySettings settings, Action refreshCallback)
    {
        _order = order;
        var command = OrderVerbalizer.GetCommandText(order);
        OrderType = settings.Order == order
            ? new TextObject("{=PAI_ORDER_CURRENT}Current • {ORDER}").SetTextVariable("ORDER", command).ToString()
            : command.ToString();
        _settings = settings;
        // A deserialized settings object can hold a null queue; the
        // CanMoveDown/DeleteOrder/MoveUp/MoveDown paths all read it.
        _settings.OrderQueue ??= new();
        _refreshCallback = refreshCallback;
    }

    [DataSourceProperty] public string OrderType { get; set; }
    [DataSourceProperty] public bool IsEnabled => _order != null && _order.Behavior != PartyAiOrderType.None;
    [DataSourceProperty] public bool CanMoveUp => IsEnabled && _settings.OrderQueue.Contains(_order);
    [DataSourceProperty]
    public bool CanMoveDown
    {
        get
        {
            if (!IsEnabled) return false;
            if (_settings.Order == _order) return _settings.OrderQueue.Count > 0;
            int index = _settings.OrderQueue.IndexOf(_order);
            return index >= 0 && index + 1 < _settings.OrderQueue.Count;
        }
    }

    public void DeleteOrder()
    {
        string title = new TextObject("{=PAIv8ekJ4gs}Are you sure?").ToString();
        InformationManager.ShowInquiry(new(title, OrderType, true, true, GameTexts.FindText("str_yes").ToString(), GameTexts.FindText("str_cancel").ToString(), () =>
        {
            if (_settings.Order == _order)
            {
                _settings.ClearOrder();
            }
            else
            {
                _settings.OrderQueue.Remove(_order);
            }
            _refreshCallback?.Invoke();
        }, null));
    }

    public void MoveUp()
    {
        if (_settings.Order == _order)
        {
            return;
        }
        int index = _settings.OrderQueue.IndexOf(_order);
        if (index < 0)
        {
            // The order left the queue while the panel was open (e.g. a
            // game tick completed it); refresh instead of RemoveAt(-1).
            _refreshCallback?.Invoke();
            return;
        }
        if (index == 0)
        {
            _settings.OrderQueue.RemoveAt(index);
            _settings.SetOrder(_order.Behavior, _order.Target);
        }
        else
        {
            _settings.OrderQueue.RemoveAt(index);
            _settings.OrderQueue.Insert(index - 1, _order);
        }
        _refreshCallback?.Invoke();
    }

    public void MoveDown()
    {
        if (!CanMoveDown) return;
        if (_settings.Order == _order)
        {
            _settings.ClearOrder();
            _settings.OrderQueue.Insert(0, _order);
        }
        else
        {
            int index = _settings.OrderQueue.IndexOf(_order);
            if (index < 0)
            {
                // The order left the queue while the panel was open (e.g. a
                // game tick completed it); refresh instead of RemoveAt(-1).
                _refreshCallback?.Invoke();
                return;
            }

            if (index == _settings.OrderQueue.Count - 1)
            {
                return;
            }

            _settings.OrderQueue.RemoveAt(index);
            _settings.OrderQueue.Insert(index + 1, _order);
        }
        _refreshCallback?.Invoke();
    }
}