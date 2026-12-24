using UnityEngine;

namespace InkRoads
{
    /// <summary>
    /// 单档机关车的街机物理调校参数。数值以米/秒、千米每小时为单位，
    /// 仅服务 Rigidbody 街机驾驶，不做真实车辆仿真。
    /// </summary>
    public struct VehicleTuning
    {
        /// <summary>最高车速（千米/小时）。</summary>
        public float topSpeedKph;
        /// <summary>加速度（米/秒²，按质量折算前直接乘以刚体质量）。</summary>
        public float acceleration;
        /// <summary>制动减速度（米/秒²）。</summary>
        public float brakeForce;
        /// <summary>手刹额外滑行阻力（米/秒²）。</summary>
        public float handbrakeDrag;
        /// <summary>基础最大转向角（度），随车速递减。</summary>
        public float steerAngleMaxDeg;
        /// <summary>横向抓地系数（越大越不容易侧滑）。</summary>
        public float lateralGrip;
        /// <summary>自然阻力系数。</summary>
        public float drag;
        /// <summary>血量上限（点数），<see cref="VehicleController.Health01"/> 按此归一。</summary>
        public float healthMax;
        /// <summary>刚体质量。</summary>
        public float bodyMass;
        /// <summary>质心相对车体原点的高度（越低越不易翻车）。</summary>
        public float centerOfMassY;

        /// <summary>最高车速（米/秒）。</summary>
        public float TopSpeedMps
        {
            get { return topSpeedKph / 3.6f; }
        }
    }

    /// <summary>
    /// 三档调校预设：素车 → 轻墨 → 螭龙机关。等级由任务模块通过
    /// <see cref="VehicleController.ApplyUpgrade"/> 下发，范围 0..<see cref="MaxLevel"/>。
    /// </summary>
    public static class VehicleTuningPresets
    {
        public const int MaxLevel = 2;

        /// <summary>按等级取调校；越界等级自动夹紧到 0 或 <see cref="MaxLevel"/>。</summary>
        public static VehicleTuning Get(int level)
        {
            switch (Mathf.Clamp(level, 0, MaxLevel))
            {
                case 1:
                    return LightInk();
                case 2:
                    return ChiDragon();
                default:
                    return StockCart();
            }
        }

        /// <summary>0 档：初始素车，稳妥但动力平平。</summary>
        private static VehicleTuning StockCart()
        {
            return new VehicleTuning
            {
                topSpeedKph = 62f,
                acceleration = 9.0f,
                brakeForce = 14f,
                handbrakeDrag = 6f,
                steerAngleMaxDeg = 32f,
                lateralGrip = 4.5f,
                drag = 0.35f,
                healthMax = 100f,
                bodyMass = 1f,
                centerOfMassY = -0.22f
            };
        }

        /// <summary>1 档：轻墨调校，加速与转向小幅提升。</summary>
        private static VehicleTuning LightInk()
        {
            return new VehicleTuning
            {
                topSpeedKph = 78f,
                acceleration = 11.0f,
                brakeForce = 16f,
                handbrakeDrag = 6.5f,
                steerAngleMaxDeg = 34f,
                lateralGrip = 5.2f,
                drag = 0.32f,
                healthMax = 112f,
                bodyMass = 1f,
                centerOfMassY = -0.24f
            };
        }

        /// <summary>2 档：螭龙机关，极速、制动与耐久全面强化。</summary>
        private static VehicleTuning ChiDragon()
        {
            return new VehicleTuning
            {
                topSpeedKph = 95f,
                acceleration = 13.5f,
                brakeForce = 19f,
                handbrakeDrag = 7f,
                steerAngleMaxDeg = 36f,
                lateralGrip = 6.0f,
                drag = 0.30f,
                healthMax = 125f,
                bodyMass = 1f,
                centerOfMassY = -0.26f
            };
        }
    }
}
