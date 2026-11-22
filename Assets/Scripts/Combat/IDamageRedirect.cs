// Lets a component take over how incoming damage is applied to its UnitHealth.
// Returns true when the damage was fully handled and must not reduce this UnitHealth directly.
public interface IDamageRedirect
{
    bool TryAbsorb(int damage);
}
