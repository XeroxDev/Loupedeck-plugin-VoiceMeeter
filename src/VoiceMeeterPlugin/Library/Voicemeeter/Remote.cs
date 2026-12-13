namespace Loupedeck.VoiceMeeterPlugin.Library.Voicemeeter
{
    using System.Runtime.Versioning;
    using System.Text;

    using Enums;

    using Extensions;
    using Helpers;

    using Microsoft.Win32;

    public static class Remote
    {
        // Don't keep loading the DLL
        private static IntPtr? _handle;
        private static volatile Boolean _loggedIn;
        private static ClientApplication ClientApplication { get; set; }

        public static RunVoicemeeterParam Version { get; set; }

        #region Parameters

        /// <summary>
        /// Gets a text value
        /// </summary>
        /// <param name="parameter"></param>
        /// <returns></returns>
        public static String GetTextParameter(String parameter)
        {
            // VBVMR_GetParameterStringW writes up to 512 wide chars; a smaller buffer gets overrun.
            var buffer = new StringBuilder(RemoteWrapper.StringParameterLength);
            var code = RemoteWrapper.InternalGetParameterW(parameter, buffer);
            return code == 0 ? buffer.ToString() : null;
        }

        /// <summary>
        /// Set a text value
        /// </summary>
        /// <param name="parameter"></param>
        /// <param name="value"></param>
        /// <returns></returns>
        public static void SetTextParameter(String parameter, String value) =>
            TestResult(RemoteWrapper.InternalSetParameterW(parameter, value));

        /// <summary>
        /// Get a named parameter
        /// </summary>
        /// <param name="parameter">Parameter name</param>
        /// <returns>float value</returns>
        public static Single GetParameter(String parameter)
        {
            Single value = 0;
            TestResult(RemoteWrapper.GetParameter(parameter, ref value));
            return value;
        }

        /// <summary>
        /// Reads an on/off parameter without reporting an error, for parameters that may not exist or not be readable
        /// (e.g. the target of a Raw Command). <paramref name="value"/> is <c>true</c> when the parameter is exactly 1.
        /// </summary>
        /// <returns><c>false</c> if the parameter could not be read</returns>
        /// <summary>
        /// Reads a numeric parameter; <c>false</c> if it's empty, unknown or Voicemeeter isn't reachable.
        /// </summary>
        public static Boolean TryGetParameter(String parameter, out Single value)
        {
            value = 0;
            return !String.IsNullOrWhiteSpace(parameter) && RemoteWrapper.GetParameter(parameter, ref value) == 0;
        }

        public static Boolean TryGetBooleanParameter(String parameter, out Boolean value)
        {
            value = false;
            if (String.IsNullOrWhiteSpace(parameter))
            {
                return false;
            }

            Single raw = 0;
            if (RemoteWrapper.GetParameter(parameter, ref raw) != 0)
            {
                return false;
            }

            value = (Int32)raw == 1;
            return true;
        }

        /// <summary>
        /// Set a named parameter
        /// </summary>
        /// <param name="parameter">Parameter name</param>
        /// <param name="value">float value</param>
        public static void SetParameter(String parameter, Single value) =>
            TestResult(RemoteWrapper.SetParameter(parameter, value));


        /// <summary>
        /// Set one or several parameters by a script
        /// </summary>
        /// <param name="parameters">One or more instructions separated by comma, semicolon or newline</param>
        public static void SetParameters(String parameters) => TestResult(RemoteWrapper.SetParameters(parameters));

        #endregion

        #region Commands

        /// <summary>
        /// Start the VoiceMeeter program
        /// </summary>
        /// <param name="voicemeterType"></param>
        public static void Start(RunVoicemeeterParam voicemeterType)
        {
            switch (RemoteWrapper.InternalRunVoicemeeter((Int32)voicemeterType))
            {
                case 0: return;
                case -1:
                    SendError(ErrorCode.NotInstalled);
                    return;
                default:
                    SendError();
                    return;
            }
        }

        /// <summary>
        /// Shutdown the VoiceMeeter program
        /// </summary>
        public static void Shutdown() => TestResult(RemoteWrapper.SetParameter(VoicemeeterCommand.Shutdown, 1));

        /// <summary>
        /// Restart the audio engine
        /// </summary>
        public static void Restart() => TestResult(RemoteWrapper.SetParameter(VoicemeeterCommand.Restart, 1));

        /// <summary>
        /// Shows the running Voicemeeter application if minimized.
        /// </summary>
        public static void Show() => TestResult(RemoteWrapper.SetParameter(VoicemeeterCommand.Show, 1));

        /// <summary>
        /// Return if the parameters have changed since the last time this method was called.
        /// </summary>
        /// <returns>&gt; 0 changed, 0 unchanged, &lt; 0 error (including an exception from the DLL)</returns>
        public static Int32 IsParametersDirty()
        {
            try
            {
                return RemoteWrapper.IsParametersDirty();
            }
            catch (Exception ex)
            {
                // Reported as an error rather than "unchanged", so repeated failures reach the disconnect logic
                // instead of silently freezing every button.
                DirtyPollFailureLog.Warning(ex, "VM parameters: dirty poll threw");
                return -1;
            }
        }

        private static readonly RateLimitedLog DirtyPollFailureLog = new(TimeSpan.FromSeconds(60));

        /// <summary>
        /// Eject Cassette
        /// </summary>
        public static void Eject() => TestResult(RemoteWrapper.SetParameter(VoicemeeterCommand.Eject, 1));

        /// <summary>
        /// Reset all configuration
        /// </summary>
        public static void Reset() => TestResult(RemoteWrapper.SetParameter(VoicemeeterCommand.Reset, 1));

        /// <summary>
        /// Load a configuation file name
        /// </summary>
        /// <param name="configurationFileName">Full path to file</param>
        public static void Load(String configurationFileName) =>
            SetTextParameter(VoicemeeterCommand.Load, configurationFileName);

        /// <summary>
        /// Save a configuration to the given file name
        /// </summary>
        /// <param name="configurationFileName">Full path to file</param>
        public static void Save(String configurationFileName) =>
            SetTextParameter(VoicemeeterCommand.Save, configurationFileName);

        #endregion

        #region Rx

        public static Single GetLevel(LevelType type, Int32 channel)
        {
            Single value = 0;
            var result = RemoteWrapper.GetLevel((Int32)type, channel, ref value);
            if (result != 0 && result != -3)
            {
                LevelFailureLog.Warning($"VM levels: GetLevel({type}, {channel}) returned {result}");
            }

            TestLevelResult(result);
            return value;
        }

        private static readonly RateLimitedLog LevelFailureLog = new(TimeSpan.FromSeconds(60));

        private static void TestLevelResult(Int32 result)
        {
            // 0: OK(no error).
            // -1: error
            // -2: no server.
            // -3: no level available
            // -4: out of range
            switch (result)
            {
                case 0: return;
                case -1:
                    SendError();
                    return;
                case -2:
                    SendError(ErrorCode.NotConnected);
                    return;
                case -3:
                    return;
                case -4:
                    SendError(ErrorCode.ChannelOutOfRange);
                    return;
                default:
                    SendError();
                    return;
            }
        }

        #endregion

        /// <summary>
        /// Logs into the Voicemeeter application.  Starts the given application (Voicemeeter, Bananna, Potato) if it is not already runnning.
        /// </summary>
        /// <param name="voicemeeterType">The Voicemeeter program to run</param>
        /// <param name="application"></param>
        /// <returns>IDisposable class to dispose when finished with the remote.</returns>
        [SupportedOSPlatform("windows")]
        public static async Task<IDisposable> Initialize(RunVoicemeeterParam voicemeeterType,
            ClientApplication application)
        {
            ClientApplication = application;
            if (_handle.HasValue == false)
            {
                // Find current version from the registry
                const String key = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
                const String key32 =
                    @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall";
                const String uninstKey = "VB:Voicemeeter {17359A74-1236-5467}";
                // if not windows, throw exception
                var voicemeeter = Registry.GetValue($"{key}\\{uninstKey}", "UninstallString", null);

                if (voicemeeter == null && Environment.Is64BitProcess)
                {
                    // Fall back to 32-bits registry
                    voicemeeter = Registry.GetValue($"{key32}\\{uninstKey}", "UninstallString", null);
                }

                if (voicemeeter == null)
                {
                    SendError(ErrorCode.NotInstalled);
                    return null;
                }

                var voicemeeterString = voicemeeter.ToString()?.Split('\\').Last();
                var directoryName = Path.GetDirectoryName(voicemeeter.ToString());
                if (directoryName == null)
                {
                    SendError(ErrorCode.NotInstalled);
                    return null;
                }

                if (voicemeeterString.ContainsNoCase('8'))
                {
                    Version = RunVoicemeeterParam.VoicemeeterPotato;
                }
                else if (voicemeeterString.ContainsNoCase("pro"))
                {
                    Version = RunVoicemeeterParam.VoicemeeterBanana;
                }
                else
                {
                    //Maybe their install EXE was named something different:)
                    var potatoPanelFile = Path.Combine(directoryName, "VBVMVAIO3_ControlPanel.exe");
                    var bananaPanelFile = Path.Combine(directoryName, "VBVMAUX_ControlPanel.exe");
                    if (File.Exists(potatoPanelFile))
                    {
                        Version = RunVoicemeeterParam.VoicemeeterPotato;
                    }
                    else if (File.Exists(bananaPanelFile))
                    {
                        Version = RunVoicemeeterParam.VoicemeeterBanana;
                    }
                    else
                    {
                        Version = RunVoicemeeterParam.Voicemeeter;
                    }
                }

                PluginLog.Info($"VM detect: version={Version}, installDir={directoryName}, executable={voicemeeterString}, remoteDll={(Environment.Is64BitProcess ? "VoicemeeterRemote64.dll" : "VoicemeeterRemote.dll")}");

                _handle = Wrapper.LoadLibrary(
                    Path.Combine(directoryName,
                        Environment.Is64BitProcess ? "VoicemeeterRemote64.dll" : "VoicemeeterRemote.dll"));
            }

            var startVoiceMeeter = voicemeeterType != RunVoicemeeterParam.None;
            // Called on every reconnect attempt, so only the outcome that changes state is logged.
            if (await Login(voicemeeterType, startVoiceMeeter).ConfigureAwait(false))
            {
                UseRunningVersion();
                PluginLog.Info($"VM login: success, currentVersion={Version}");
                return new VoicemeeterClient();
            }

            return null;
        }

        /// <summary>
        /// Logs into the Voicemeeter Remote API.
        /// A login that returns <see cref="LoginResponse.VoicemeeterNotRunning"/> still opens a remote session; the DLL
        /// attaches to Voicemeeter by itself once it is launched. That session is kept open and later calls only probe
        /// for the server instead of logging in again (a second login would return <see cref="LoginResponse.AlreadyLoggedIn"/>).
        /// </summary>
        public static async Task<Boolean> Login(RunVoicemeeterParam voicemeeterType, Boolean startIfMissing = true)
        {
            if (!_loggedIn)
            {
                var response = LoginOnce();
                if (response == LoginResponse.AlreadyLoggedIn)
                {
                    // A session we did not track is still open; reset it and try once more.
                    PluginLog.Warning("VM login attempt: unexpected existing session, logging out and retrying");
                    RemoteWrapper.Logout();
                    response = LoginOnce();
                }

                switch (response)
                {
                    case LoginResponse.Ok:
                        _loggedIn = true;
                        PluginLog.Verbose("VM login attempt: connected");
                        // Prime the parameter cache so the first reads return current values.
                        IsParametersDirty();
                        return true;

                    case LoginResponse.VoicemeeterNotRunning:
                        _loggedIn = true;
                        PluginLog.Info("VM login attempt: session open, waiting for Voicemeeter to start");
                        break;

                    default:
                        PluginLog.Warning($"VM login attempt: failed with response={response}");
                        return false;
                }
            }

            if (IsServerAvailable())
            {
                PluginLog.Info("VM login attempt: Voicemeeter is now available");
                IsParametersDirty();
                return true;
            }

            if (startIfMissing)
            {
                PluginLog.Warning($"VM login attempt: not running, starting requestedType={voicemeeterType}");
                Start(voicemeeterType);
                await Task.Delay(2000).ConfigureAwait(false);

                if (IsServerAvailable())
                {
                    IsParametersDirty();
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Reads the edition of the running Voicemeeter. The install folder can hold more than one edition, so this is
        /// more reliable than the edition worked out from the registry and the installed files.
        /// </summary>
        /// <returns><c>false</c> if Voicemeeter isn't reachable or reports an unknown type</returns>
        public static Boolean TryGetRunningVersion(out RunVoicemeeterParam version)
        {
            version = RunVoicemeeterParam.None;
            var type = 0;
            if (RemoteWrapper.GetVoicemeeterType(ref type) != 0)
            {
                return false;
            }

            // 1 = Voicemeeter, 2 = Banana, 3 = Potato. 4-6 (the x64 builds in VBVMR_RunVoicemeeter) map to the same editions.
            if (type is < 1 or > 6)
            {
                return false;
            }

            version = (RunVoicemeeterParam)((type - 1) % 3 + 1);
            return true;
        }

        /// <summary>
        /// Switches <see cref="Version"/> to the running edition when it differs from the detected one.
        /// </summary>
        private static void UseRunningVersion()
        {
            if (!TryGetRunningVersion(out var running) || running == Version)
            {
                return;
            }

            // Per-channel actions and the Potato-only actions are set up for the edition known when the plugin loaded.
            PluginLog.Warning($"VM detect: running edition is {running}, not {Version}; using {running}. Actions already created for {Version} keep its channel counts until the plugin reloads.");
            Version = running;
        }

        /// <summary>
        /// Closes the remote session opened by <see cref="Login"/>.
        /// </summary>
        public static void Logout()
        {
            _loggedIn = false;
            RemoteWrapper.Logout();
        }

        private static LoginResponse LoginOnce() => (LoginResponse)RemoteWrapper.LoginVoicemeeter();

        /// <summary>
        /// Returns whether the remote session can currently reach a running Voicemeeter.
        /// </summary>
        public static Boolean IsServerAvailable()
        {
            var type = 0;
            return RemoteWrapper.GetVoicemeeterType(ref type) == 0;
        }

        private static void TestResult(Int32 result)
        {
            //0: OK(no error).
            //-1: error
            //-2: no server.
            //-3: unknown parameter
            //-5: structure mismatch
            switch (result)
            {
                case 0: return;
                case -1:
                    SendError(ErrorCode.ParameterError);
                    return;
                case -2:
                    SendError(ErrorCode.NotConnected);
                    return;
                case -3:
                    SendError(ErrorCode.ParameterNotFound);
                    return;
                case -5:
                    SendError(ErrorCode.StructureMismatch);
                    return;
                default:
                    SendError();
                    return;
            }
        }

        private static void SendError(ErrorCode errorCode = ErrorCode.None)
        {
            // Reporting an error must never throw into the caller (e.g. a refresh, which would drop the session).
            var plugin = ClientApplication?.Plugin;
            if (plugin == null)
            {
                return;
            }

            try
            {
                plugin.SetStatus(PluginStatus.Error, errorCode);
            }
            catch (Exception ex)
            {
                PluginLog.Verbose(ex, $"VM status: failed to report error {errorCode}");
            }
        }
    }
}
