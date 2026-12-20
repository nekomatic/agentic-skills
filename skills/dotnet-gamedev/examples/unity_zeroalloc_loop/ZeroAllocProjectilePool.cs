namespace Example.GameCore;

internal struct ProjectileState
{
    internal bool Active;
    internal float X;
    internal float Y;
    internal float VelocityX;
    internal float VelocityY;
    internal float RemainingSeconds;
}

internal sealed class ZeroAllocProjectilePool(int capacity)
{
    private readonly ProjectileState[] _items = new ProjectileState[Math.Max(1, capacity)];

    internal bool TrySpawn(float x, float y, float vx, float vy, float lifetimeSeconds)
    {
        Span<ProjectileState> slots = _items.AsSpan();
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].Active)
            {
                continue;
            }

            slots[i] = new ProjectileState
            {
                Active = true,
                X = x,
                Y = y,
                VelocityX = vx,
                VelocityY = vy,
                RemainingSeconds = lifetimeSeconds
            };
            return true;
        }

        return false;
    }

    internal int StepAll(float fixedDeltaSeconds)
    {
        int activeCount = 0;
        Span<ProjectileState> slots = _items.AsSpan();
        for (int i = 0; i < slots.Length; i++)
        {
            ref ProjectileState slot = ref slots[i];
            if (!slot.Active)
            {
                continue;
            }

            slot.X += slot.VelocityX * fixedDeltaSeconds;
            slot.Y += slot.VelocityY * fixedDeltaSeconds;
            slot.RemainingSeconds -= fixedDeltaSeconds;

            if (slot.RemainingSeconds <= 0f)
            {
                slot = default;
            }
            else
            {
                activeCount++;
            }
        }

        return activeCount;
    }
}
