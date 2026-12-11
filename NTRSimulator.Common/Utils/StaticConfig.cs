namespace NTRSimulator.Common.Utils
{
    public static class StaticConfig
    {
        public const string GameServerHost = "127.0.0.1";

        public const int GameServerPort = 7001;

        public static string GameServerAddress => $"{GameServerHost}:{GameServerPort}";

        public static string ResourceDir = Path.Join(Path.GetDirectoryName(AppContext.BaseDirectory), "Resources");

        public static string PcapDir = Path.Join(ResourceDir, "Packets");

        public const string ClientVersion = "4.0.5136";

        public const string AbResourceVersion = "4.0.5136.15428.29758";

        public const string GameClientVersion = "4.0.5136";

        public const string StcVersion = "1214807";

        public const string ResUrlCdn = "https://gf2-cn.cdn.sunborngame.com/game_resources";

        public const string ResUrlOss = "https://gf2.oss-cn-beijing.aliyuncs.com/game_resources";

        public static string StcTableZipUrl => $"{ResUrlCdn}/data/{StcVersion}/bk_stc_pb.zip";

        public const string BinaryVersion = "4.0.5136.3390";

        public const string MustUpdateVersionClient = "14870.28655";

        public const string MustUpdateVersionBin = "3257";

        public const string MustUpdateVersionStc = "1192505";

        public const int GameNoticeListVersion = 1001;
    }
}
