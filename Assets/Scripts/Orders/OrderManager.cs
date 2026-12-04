using System;
using Fusion;
using UnityEngine;

public class OrderManager : NetworkBehaviour
{
    public static OrderManager Instance { get; private set; }

    [SerializeField] private OrderCatalog catalog;
    [SerializeField] private float minSeconds = 20f;
    [SerializeField] private float maxSeconds = 40f;

    [Networked, Capacity(10)]
    public NetworkLinkedList<int> ReceivedOrders => default;

    [Networked]
    private TickTimer nextOrderTimer { get; set; }

    public static event Action OnOrdersChanged;
    private int lastCount = -1;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (!HasStateAuthority || DayManager.Instance == null || !DayManager.Instance.Object.IsValid)
        {
            return;
        }

        DayPhase currentPhase = DayManager.Instance.CurrentPhase;

        if (currentPhase == DayPhase.Night)
        {
            if (ReceivedOrders.Count > 0)
            {
                int pendingCount = ReceivedOrders.Count;
                for (int i = 0; i < pendingCount; i++)
                {
                    DayManager.Instance.RegisterOrderFailed();
                }

                ReceivedOrders.Clear();
            }

            nextOrderTimer = TickTimer.None;
            return;
        }

        if (currentPhase != DayPhase.ActiveShift)
        {
            nextOrderTimer = TickTimer.None;
            return;
        }

        if (!nextOrderTimer.IsRunning)
        {
            ScheduleNextOrder();
            return;
        }

        if (nextOrderTimer.Expired(Runner))
        {
            CreateRandomOrder();
            ScheduleNextOrder();
        }
    }

    private void ScheduleNextOrder()
    {
        nextOrderTimer = TickTimer.CreateFromSeconds(Runner, UnityEngine.Random.Range(minSeconds, maxSeconds));
    }

    private void CreateRandomOrder()
    {
        if (catalog == null || catalog.orders.Count == 0)
        {
            return;
        }

        if (ReceivedOrders.Count < ReceivedOrders.Capacity)
        {
            OrderData order = catalog.orders[UnityEngine.Random.Range(0, catalog.orders.Count)];
            ReceivedOrders.Add(order.id);
            Debug.Log($"Order #{order.id}, total size: {order.TotalSizeValue}, ideal box: {order.IdealBoxSize}");
        }
    }

    public override void Render()
    {
        if (Object == null || !Object.IsValid)
        {
            return;
        }

        if (ReceivedOrders.Count != lastCount)
        {
            lastCount = ReceivedOrders.Count;
            OnOrdersChanged?.Invoke();
        }
    }

    public OrderData GetOrder(int id)
    {
        return catalog.GetById(id);
    }
}