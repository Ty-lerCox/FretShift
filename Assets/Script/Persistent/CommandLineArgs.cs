using System;
using System.Linq;
using UnityEngine;

namespace YARG
{
    [DefaultExecutionOrder(-4999)]
    public static class CommandLineArgs
    {
        // Yes, the arguments should probably be prefixed with "--", however, this is based upon
        // Unity's existing command line arguments to make them consistent in style.

        /// <summary>
        /// Whether or not the game should be launched in offline mode. Offline mode disables
        /// online features such as fetching the OpenSource icons.
        /// </summary>
        private const string OFFLINE_ARG = "-offline";

        /// <summary>
        /// Defines whether we should save frame time data to replays
        /// </summary>
        private const string VERBOSE_REPLAYS = "-verbose-replays";

        /// <summary>
        /// Used to select the language the game will be launched in. The argument after should be
        /// the language code.
        /// </summary>
        private const string LANGUAGE_ARG = "-lang";

        /// <summary>
        /// Used to reference the download location of YARG and all of its setlists (by the launcher).
        /// The argument after should be the download location path.
        /// </summary>
        private const string DOWNLOAD_LOCATION_ARG = "-download-location";

        private const string PERSISTENT_DATA_PATH_ARG = "-persistent-data-path";
        private const string ONLINE_AUTO_HOST_ARG = "-online-auto-host";
        private const string ONLINE_AUTO_JOIN_ARG = "-online-auto-join";
        private const string ONLINE_SELFTEST_OUT_ARG = "-online-selftest-out";
        private const string ONLINE_JOIN_INVITE_ARG = "-join";

        public static bool Offline { get; private set; }

        public static bool VerboseReplays { get; private set; }

        public static string Language           { get; private set; }
        public static string DownloadLocation   { get; private set; }
        public static string PersistentDataPath { get; private set; }

        public static int    OnlineAutoHostPort    { get; private set; }
        public static string OnlineAutoJoinAddress { get; private set; }
        public static string OnlineAutoPin         { get; private set; }
        public static string OnlineSelfTestOut     { get; private set; }
        public static string OnlineJoinInviteUri   { get; private set; }


        private static bool _initialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        public static void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }
            _initialized = true;
            InitCommandLineArgs();
        }

        private static void InitCommandLineArgs()
        {
            var args = Environment.GetCommandLineArgs();

            // Remember, the first argument is always the application itself
            for (int i = 1; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case OFFLINE_ARG:
                        Offline = true;
                        break;
                    case VERBOSE_REPLAYS:
                        VerboseReplays = true;
                        break;
                    case LANGUAGE_ARG:
                        i++;
                        if (i < args.Length)
                        {
                            Language = args[i];
                        }

                        break;
                    case DOWNLOAD_LOCATION_ARG:
                        i++;
                        if (i < args.Length)
                        {
                            DownloadLocation = args[i];
                        }

                        break;
                    case PERSISTENT_DATA_PATH_ARG:
                        i++;
                        if (i < args.Length)
                        {
                            PersistentDataPath = args[i];
                        }

                        break;
                    case ONLINE_AUTO_HOST_ARG:
                        if (i + 1 < args.Length && int.TryParse(args[i + 1], out int hostPort))
                        {
                            OnlineAutoHostPort = hostPort;
                            i++;
                            if (i + 1 < args.Length && !args[i + 1].StartsWith("-", StringComparison.Ordinal))
                            {
                                OnlineAutoPin = args[++i];
                            }
                        }

                        break;
                    case ONLINE_AUTO_JOIN_ARG:
                        if (i + 1 < args.Length)
                        {
                            OnlineAutoJoinAddress = args[++i];
                            if (i + 1 < args.Length && !args[i + 1].StartsWith("-", StringComparison.Ordinal))
                            {
                                OnlineAutoPin = args[++i];
                            }
                        }

                        break;
                    case ONLINE_SELFTEST_OUT_ARG:
                        if (i + 1 < args.Length)
                        {
                            OnlineSelfTestOut = args[++i];
                        }

                        break;
                    case ONLINE_JOIN_INVITE_ARG:
                        if (i + 1 < args.Length)
                        {
                            OnlineJoinInviteUri = args[++i];
                        }

                        break;
                    default:
                        if (args[i] != null && args[i].StartsWith("fretshift://", StringComparison.OrdinalIgnoreCase))
                        {
                            OnlineJoinInviteUri = args[i];
                        }

                        break;
                }
            }
        }
    }
}