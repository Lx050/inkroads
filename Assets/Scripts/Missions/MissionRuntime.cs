namespace InkRoads
{
    /// <summary>
    /// 单任务运行时状态。
    /// 送信/寻卷：Stage 0=取件，1=送达；巡山：Stage 为当前待通过的标亭序号（越过末亭后为终点）。
    /// </summary>
    internal sealed class MissionRuntime
    {
        public string Id;
        public MissionStatus Status;
        public int Stage;
        public float TimeLeft;
        public bool Rewarded;

        public MissionRuntime(string id)
        {
            Id = id;
            Status = MissionStatus.Idle;
            Stage = 0;
            TimeLeft = 0f;
            Rewarded = false;
        }

        public void ResetRuntime()
        {
            Status = MissionStatus.Idle;
            Stage = 0;
            TimeLeft = 0f;
            Rewarded = false;
        }

        public void ArmForRetry()
        {
            Status = MissionStatus.Active;
            Stage = 0;
            TimeLeft = 0f;
        }
    }
}
