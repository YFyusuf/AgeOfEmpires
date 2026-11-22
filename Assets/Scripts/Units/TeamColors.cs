using Fusion;
using UnityEngine;

// Fixed colour per player slot so both screens agree: Host = blue, Client = red.
// Valid for the 2-player Host/Client session: the owner is the host exactly when
// "owned by me" matches "I am the server".
public static class TeamColors
{
    public static readonly Color Host = new Color(0.15f, 0.45f, 1f);
    public static readonly Color Client = new Color(0.95f, 0.2f, 0.18f);

    public static bool TryGet(NetworkObject owned, out Color color)
    {
        color = Color.white;
        if (owned == null || !owned.IsValid || owned.Runner == null || owned.InputAuthority == PlayerRef.None)
            return false;
        bool mine = owned.InputAuthority == owned.Runner.LocalPlayer;
        color = mine == owned.Runner.IsServer ? Host : Client;
        return true;
    }
}
