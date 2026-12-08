using Fusion;
using UnityEngine;

public static class PlayerLookup
{
    public static PlayerGrab FindGrab(NetworkRunner runner, PlayerRef playerRef)
    {
        NetworkObject playerObj = runner.GetPlayerObject(playerRef);
        if (playerObj != null && playerObj.TryGetComponent(out PlayerGrab playerGrab))
        {
            return playerGrab;
        }
        foreach (PlayerGrab grabber in Object.FindObjectsByType<PlayerGrab>(FindObjectsSortMode.None))
        {
            if (grabber.Object != null && grabber.Object.InputAuthority == playerRef)
            {
                return grabber;
            }
        }
        return null;
    }

    public static PlayerGrab FindLocalGrab()
    {
        foreach (PlayerGrab grabber in Object.FindObjectsByType<PlayerGrab>(FindObjectsSortMode.None))
        {
            if (grabber.Object != null && grabber.Object.HasInputAuthority)
            {
                return grabber;
            }
        }
        return null;
    }
}
