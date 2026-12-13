namespace Loupedeck.VoiceMeeterPlugin.Library.Voicemeeter
{
    using System.Runtime.InteropServices;
    using System.Text;

    /// <summary>
    /// Entry point for every call into the native Voicemeeter Remote API.
    /// The Remote API is not thread-safe and must not be used after <c>VBVMR_Logout</c>, so every
    /// call is serialized through <see cref="Sync"/> and calls that need a session are refused
    /// (returning -2, "no server") while no session is held. An access violation inside the native
    /// DLL cannot be caught in .NET and would terminate the whole plugin service.
    /// </summary>
    internal static class RemoteWrapper
    {
        // Buffer size the Remote API requires for VBVMR_GetParameterStringW (512 wide chars).
        internal const Int32 StringParameterLength = 512;

        // Return code the Remote API uses for "no server".
        private const Int32 NoServer = -2;

        private static readonly Object Sync = new();
        private static Boolean _loggedIn;

        internal static Int32 LoginVoicemeeter()
        {
            lock (Sync)
            {
                var result = Environment.Is64BitProcess
                    ? RemoteWrapper64.LoginVoicemeeter()
                    : RemoteWrapper32.LoginVoicemeeter();

                // Ok (0), VoicemeeterNotRunning (1) and AlreadyLoggedIn (-2) all leave the DLL holding a session.
                if (result is (Int32)LoginResponse.Ok or (Int32)LoginResponse.VoicemeeterNotRunning or (Int32)LoginResponse.AlreadyLoggedIn)
                {
                    _loggedIn = true;
                }

                return result;
            }
        }

        internal static Int32 Logout()
        {
            lock (Sync)
            {
                if (!_loggedIn)
                {
                    return 0;
                }

                _loggedIn = false;
                return Environment.Is64BitProcess
                    ? RemoteWrapper64.Logout()
                    : RemoteWrapper32.Logout();
            }
        }


        /// <summary>
        /// Logs out and in again as one step, so no other call runs in between and sees "not logged in".
        /// Returns the login result.
        /// </summary>
        internal static Int32 Relogin()
        {
            lock (Sync)
            {
                Logout();
                return LoginVoicemeeter();
            }
        }

        internal static Int32 InternalRunVoicemeeter(Int32 voicemeterType)
        {
            lock (Sync)
            {
                return Environment.Is64BitProcess
                    ? RemoteWrapper64.InternalRunVoicemeeter(voicemeterType)
                    : RemoteWrapper32.InternalRunVoicemeeter(voicemeterType);
            }
        }

        internal static Int32 GetVoicemeeterType(ref Int32 type)
        {
            lock (Sync)
            {
                if (!_loggedIn)
                {
                    return NoServer;
                }

                return Environment.Is64BitProcess
                    ? RemoteWrapper64.GetVoicemeeterType(ref type)
                    : RemoteWrapper32.GetVoicemeeterType(ref type);
            }
        }

        internal static Int32 GetParameter(String szParamName, ref Single value)
        {
            lock (Sync)
            {
                if (!_loggedIn)
                {
                    return NoServer;
                }

                return Environment.Is64BitProcess
                    ? RemoteWrapper64.GetParameter(szParamName, ref value)
                    : RemoteWrapper32.GetParameter(szParamName, ref value);
            }
        }

        internal static Int32 SetParameter(String szParamName, Single value)
        {
            lock (Sync)
            {
                if (!_loggedIn)
                {
                    return NoServer;
                }

                return Environment.Is64BitProcess
                    ? RemoteWrapper64.SetParameter(szParamName, value)
                    : RemoteWrapper32.SetParameter(szParamName, value);
            }
        }

        internal static Int32 InternalGetParameterW(String szParamName, StringBuilder value)
        {
            if (value.Capacity < StringParameterLength)
            {
                throw new ArgumentException($"Buffer must hold at least {StringParameterLength} characters.", nameof(value));
            }

            lock (Sync)
            {
                if (!_loggedIn)
                {
                    return NoServer;
                }

                return Environment.Is64BitProcess
                    ? RemoteWrapper64.InternalGetParameterW(szParamName, value)
                    : RemoteWrapper32.InternalGetParameterW(szParamName, value);
            }
        }

        internal static Int32 InternalSetParameterW(String szParamName, String value)
        {
            lock (Sync)
            {
                if (!_loggedIn)
                {
                    return NoServer;
                }

                return Environment.Is64BitProcess
                    ? RemoteWrapper64.InternalSetParameterW(szParamName, value)
                    : RemoteWrapper32.InternalSetParameterW(szParamName, value);
            }
        }

        internal static Int32 IsParametersDirty()
        {
            lock (Sync)
            {
                if (!_loggedIn)
                {
                    return NoServer;
                }

                return Environment.Is64BitProcess
                    ? RemoteWrapper64.IsParametersDirty()
                    : RemoteWrapper32.IsParametersDirty();
            }
        }

        internal static Int32 GetLevel(Int32 nType, Int32 nuChannel, ref Single value)
        {
            lock (Sync)
            {
                if (!_loggedIn)
                {
                    return NoServer;
                }

                return Environment.Is64BitProcess
                    ? RemoteWrapper64.GetLevel(nType, nuChannel, ref value)
                    : RemoteWrapper32.GetLevel(nType, nuChannel, ref value);
            }
        }

        public static Int32 SetParameters(String szParameters)
        {
            lock (Sync)
            {
                if (!_loggedIn)
                {
                    return NoServer;
                }

                return Environment.Is64BitProcess
                    ? RemoteWrapper64.SetParameters(szParameters)
                    : RemoteWrapper32.SetParameters(szParameters);
            }
        }
    }


    internal static class RemoteWrapper32
    {
        [DllImport("VoicemeeterRemote.dll", EntryPoint = "VBVMR_Login", CallingConvention = CallingConvention.StdCall)]
        internal static extern Int32 LoginVoicemeeter();

        [DllImport("VoicemeeterRemote.dll", EntryPoint = "VBVMR_Logout")]
        internal static extern Int32 Logout();

        [DllImport("VoicemeeterRemote.dll", EntryPoint = "VBVMR_RunVoicemeeter")]
        internal static extern Int32 InternalRunVoicemeeter(Int32 voicemeterType);

        // returns 0: OK, -1: cannot get client, -2: no server.
        // long __stdcall VBVMR_GetVoicemeeterType(long * pType);
        [DllImport("VoicemeeterRemote.dll", EntryPoint = "VBVMR_GetVoicemeeterType")]
        internal static extern Int32 GetVoicemeeterType(ref Int32 type);

        // Get/Set Parameters return codes
        // returns 0: OK (no error).
        //        -1: error
        //        -2: no server.
        //        -3: unknown parameter
        //        -5: structure mismatch

        // long __stdcall VBVMR_GetParameterFloat(char * szParamName, float * pValue);
        [DllImport("VoicemeeterRemote.dll", EntryPoint = "VBVMR_GetParameterFloat")]
        internal static extern Int32 GetParameter(String szParamName, ref Single value);

        // long __stdcall VBVMR_SetParameterFloat(char * szParamName, float Value);
        [DllImport("VoicemeeterRemote.dll", EntryPoint = "VBVMR_SetParameterFloat")]
        internal static extern Int32 SetParameter(String szParamName, Single value);

        //long __stdcall VBVMR_GetParameterStringA(char* szParamName, char* szString);
        //long __stdcall VBVMR_GetParameterStringW(char* szParamName, unsigned short* wszString);
        [DllImport("VoicemeeterRemote.dll", EntryPoint = "VBVMR_GetParameterStringW",
            CallingConvention = CallingConvention.StdCall)]
        internal static extern Int32 InternalGetParameterW(
            [MarshalAs(UnmanagedType.LPStr)] String szParamName, // char*
            [MarshalAs(UnmanagedType.LPWStr)] StringBuilder value); // unsigned short*

        // long __stdcall VBVMR_SetParameterStringA(char* szParamName, char* szString);
        // long __stdcall VBVMR_SetParameterStringW(char* szParamName, unsigned short* wszString);
        [DllImport("VoicemeeterRemote.dll", EntryPoint = "VBVMR_SetParameterStringW",
            CallingConvention = CallingConvention.StdCall)]
        internal static extern Int32 InternalSetParameterW(
            [MarshalAs(UnmanagedType.LPStr)] String szParamName, // char*
            [MarshalAs(UnmanagedType.LPWStr)] String value); // unsigned short*

        // Check if parameters have changed.
        // Call this function periodically (typically every 10 or 20ms).
        // (this function must be called from one thread only)
        // returns:  0: no new paramters.
        //           1: New parameters -> update your display.
        //          -1: error(unexpected)
        //          -2: no server.
        // long __stdcall VBVMR_IsParametersDirty(void);
        [DllImport("VoicemeeterRemote.dll", EntryPoint = "VBVMR_IsParametersDirty")]
        internal static extern Int32 IsParametersDirty();

        // long __stdcall VBVMR_GetLevel(long nType, long nuChannel, float* pValue);
        [DllImport("VoicemeeterRemote.dll", EntryPoint = "VBVMR_GetLevel")]
        internal static extern Int32 GetLevel(Int32 nType, Int32 nuChannel, ref Single value);

        // long __stadcall VBVMR_SetParameters(char* szParameters)
        // long __stadcall VBVMR_SetParameters(unsigned short* szParameters)
        [DllImport("VoicemeeterRemote.dll", EntryPoint = "VBVMR_SetParametersW",
            CallingConvention = CallingConvention.StdCall)]
        public static extern Int32 SetParameters([MarshalAs(UnmanagedType.LPWStr)] String szParameters);
    }


    internal static class RemoteWrapper64
    {
        [DllImport("VoicemeeterRemote64.dll", EntryPoint = "VBVMR_Login",
            CallingConvention = CallingConvention.StdCall)]
        internal static extern Int32 LoginVoicemeeter();

        [DllImport("VoicemeeterRemote64.dll", EntryPoint = "VBVMR_Logout")]
        internal static extern Int32 Logout();

        [DllImport("VoicemeeterRemote64.dll", EntryPoint = "VBVMR_RunVoicemeeter")]
        internal static extern Int32 InternalRunVoicemeeter(Int32 voicemeterType);

        // returns 0: OK, -1: cannot get client, -2: no server.
        // long __stdcall VBVMR_GetVoicemeeterType(long * pType);
        [DllImport("VoicemeeterRemote64.dll", EntryPoint = "VBVMR_GetVoicemeeterType")]
        internal static extern Int32 GetVoicemeeterType(ref Int32 type);

        // Get/Set Parameters return codes
        // returns 0: OK (no error).
        //        -1: error
        //        -2: no server.
        //        -3: unknown parameter
        //        -5: structure mismatch

        // long __stdcall VBVMR_GetParameterFloat(char * szParamName, float * pValue);
        [DllImport("VoicemeeterRemote64.dll", EntryPoint = "VBVMR_GetParameterFloat")]
        internal static extern Int32 GetParameter(String szParamName, ref Single value);

        // long __stdcall VBVMR_SetParameterFloat(char * szParamName, float Value);
        [DllImport("VoicemeeterRemote64.dll", EntryPoint = "VBVMR_SetParameterFloat")]
        internal static extern Int32 SetParameter(String szParamName, Single value);

        //long __stdcall VBVMR_GetParameterStringA(char* szParamName, char* szString);
        //long __stdcall VBVMR_GetParameterStringW(char* szParamName, unsigned short* wszString);
        [DllImport("VoicemeeterRemote64.dll", EntryPoint = "VBVMR_GetParameterStringW",
            CallingConvention = CallingConvention.StdCall)]
        internal static extern Int32 InternalGetParameterW(
            [MarshalAs(UnmanagedType.LPStr)] String szParamName, // char*
            [MarshalAs(UnmanagedType.LPWStr)] StringBuilder value); // unsigned short*

        // long __stdcall VBVMR_SetParameterStringA(char* szParamName, char* szString);
        // long __stdcall VBVMR_SetParameterStringW(char* szParamName, unsigned short* wszString);
        [DllImport("VoicemeeterRemote64.dll", EntryPoint = "VBVMR_SetParameterStringW",
            CallingConvention = CallingConvention.StdCall)]
        internal static extern Int32 InternalSetParameterW(
            [MarshalAs(UnmanagedType.LPStr)] String szParamName, // char*
            [MarshalAs(UnmanagedType.LPWStr)] String value); // unsigned short*

        // Check if parameters have changed.
        // Call this function periodically (typically every 10 or 20ms).
        // (this function must be called from one thread only)
        // returns:  0: no new paramters.
        //           1: New parameters -> update your display.
        //          -1: error(unexpected)
        //          -2: no server.
        // long __stdcall VBVMR_IsParametersDirty(void);
        [DllImport("VoicemeeterRemote64.dll", EntryPoint = "VBVMR_IsParametersDirty")]
        internal static extern Int32 IsParametersDirty();

        // long __stdcall VBVMR_GetLevel(long nType, long nuChannel, float* pValue);
        [DllImport("VoicemeeterRemote64.dll", EntryPoint = "VBVMR_GetLevel")]
        internal static extern Int32 GetLevel(Int32 nType, Int32 nuChannel, ref Single value);

        // long __stadcall VBVMR_SetParameters(char* szParameters)
        // long __stadcall VBVMR_SetParameters(unsigned short* szParameters)
        [DllImport("VoicemeeterRemote64.dll", EntryPoint = "VBVMR_SetParametersW",
            CallingConvention = CallingConvention.StdCall)]
        public static extern Int32 SetParameters([MarshalAs(UnmanagedType.LPWStr)] String szParameters);
    }
}