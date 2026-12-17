using System;

namespace PubNubMessaging.Tests
{
    public static class PubnubCommon
    {
        private static readonly string EnvPAMServerSideRun = Environment.GetEnvironmentVariable("PN_PAM_SERVER_SIDE");
        private static readonly string EnvPublishKey = Environment.GetEnvironmentVariable("PN_PAM_PUB_KEY");
        private static readonly string EnvSubscribeKey = Environment.GetEnvironmentVariable("PN_PAM_SUB_KEY");
        private static readonly string EnvSecretKey = Environment.GetEnvironmentVariable("PN_PAM_SEC_KEY");
        private static readonly string EnvOrigin = Environment.GetEnvironmentVariable("PN_ORIGIN");

        public static readonly bool PAMServerSideRun = (!string.IsNullOrEmpty(EnvPAMServerSideRun) && EnvPAMServerSideRun == "1");
        public static readonly bool PAMServerSideGrant = !PAMServerSideRun;
        public static readonly bool SuppressAuthKey = PAMServerSideRun;
        public static readonly bool EnableStubTest = false;

        //USE demo-36 keys for unit tests
        public static readonly string PublishKey = string.IsNullOrEmpty(EnvPublishKey) ? "demo-36" : EnvPublishKey;
        public static readonly string SubscribeKey = string.IsNullOrEmpty(EnvSubscribeKey) ? "demo-36" : EnvSubscribeKey;
        public static readonly string SecretKey = string.IsNullOrEmpty(EnvSecretKey) ? "demo-36" : EnvSecretKey;

        public static readonly string Origin = string.IsNullOrEmpty(EnvOrigin) ? "ps.pndsn.com" : EnvOrigin;
        public static readonly string StubOrign = "localhost:9191";
        public static readonly string EncodedSDK = "PubNubCSharp";

        public static string GrantToken = "";

        public static readonly string NonPAMPublishKey = Environment.GetEnvironmentVariable("PN_PUB_KEY");
        public static readonly string NONPAMSubscribeKey = Environment.GetEnvironmentVariable("PN_SUB_KEY");

        public static readonly string DataSyncSubscribeKey = Environment.GetEnvironmentVariable("PN_DS_SUB_KEY");
        public static readonly string DataSyncPublishKey = Environment.GetEnvironmentVariable("PN_DS_PUB_KEY");
        public static readonly string DataSyncSecretKey = Environment.GetEnvironmentVariable("PN_DS_SEC_KEY");

        public static readonly string CategorySubscribeKey = Environment.GetEnvironmentVariable("PN_CAT_SUB_KEY");
        public static readonly string CategoryPublishKey = Environment.GetEnvironmentVariable("PN_CAT_PUB_KEY");
        public static readonly string CategorySecretKey = Environment.GetEnvironmentVariable("PN_CAT_SEC_KEY");

        static PubnubCommon()
        {
        }
    }
}