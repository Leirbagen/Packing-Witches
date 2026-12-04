using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.PlayerLoop;
using UnityEngine.SocialPlatforms;

public class DirtSpot : NetworkBehaviour
{
    public static readonly List<DirtSpot> Active = new List<DirtSpot>();
    [SerializeField] private int maxDirt = 3;
    [SerializeField] private float minScaleFactor = 0.3f;
    [Networked, OnChangedRender(nameof(OnDirtChanged))]
    public int Remaining { get; set; }
    private Vector3 baseScale;

    private void Awake()
    {
        baseScale = transform.localScale;
    }

    public override void Spawned()
    {
        Active.Add(this);
        if(HasStateAuthority)
        {
            Remaining = maxDirt;
        }
        UpdateVisual();
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        Active.Remove(this);
    }

    public void Clean()
    {
        if(!HasStateAuthority)
        {
            return;
        }
        Remaining = Remaining - 1;
        if(Remaining <=0)
        {
            Runner.Despawn(Object);
        }
    }

    private void OnDirtChanged()
    {
        UpdateVisual();
    }

    private void UpdateVisual()
    {
        float percent = (float)Remaining / Mathf.Max(1, maxDirt);
        float factor = Mathf.Lerp(minScaleFactor, 1f, percent);
        transform.localScale = new Vector3(baseScale.x * factor, baseScale.y, baseScale.z * factor);
    }
}
