namespace Lanefront.Sim
{
    /// <summary>Mutable simulation state for one player's home base and automated turret.</summary>
    public struct BaseData
    {
        public byte Owner;
        public byte Lane;
        public bool IsAwake;
        public float PosS;
        public float Hp;
        public float MaxHp;
        public float TurretCooldown;
        public ushort TargetId;
        public float DamageDelta;
    }
}
