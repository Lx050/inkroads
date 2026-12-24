using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 步行角色全部可调常量。集中配置，便于移动端调参与性能收敛。
    /// 单位：米 / 秒 / 米每二次方秒；Y 向上。
    /// </summary>
    public static class OnFootConfig
    {
        // ---- 移动速度（米/秒）----
        public const float WalkSpeed = 2.4f;
        public const float SprintSpeed = 4.6f;

        // ---- 重力与跳跃 ----
        public const float Gravity = -18f;
        public const float JumpHeight = 0.9f;
        /// <summary>接地时把角色吸在地面上的竖向速度，防止下坡时离地弹跳。</summary>
        public const float GroundStick = -3f;

        // ---- CharacterController 形体 ----
        public const float ControllerHeight = 1.7f;
        public const float ControllerRadius = 0.25f;
        public const float SlopeLimit = 48f;
        public const float StepOffset = 0.35f;
        public const float SkinWidth = 0.08f;

        // ---- 转向与步态 ----
        /// <summary>朝向插值速率（越大转身越快）。</summary>
        public const float RotationLerp = 10f;
        public const float BobFrequencyWalk = 7.5f;
        public const float BobFrequencySprint = 11f;
        public const float BobAmplitude = 0.045f;

        // ---- 掉落救援与边界 ----
        public const float RescueMargin = 2f;
        /// <summary>未配置世界边界时的默认坠落救援高度（米）。</summary>
        public const float DefaultRescueFloorY = -30f;
    }
}
