namespace HollowHost.Combat
{
    /// <summary>
    /// Interface implemented by any entity (such as the Player / Host) whose skills can be drained or sealed by boss attacks.
    /// </summary>
    public interface ISkillDrainable
    {
        /// <summary>
        /// Drains or seals a skill/ability from the target for a specified duration or until recovered.
        /// </summary>
        /// <param name="drainDuration">Duration in seconds that the ability is disabled/sealed.</param>
        void DrainSkill(float drainDuration);
    }
}
