// Adapted from the Accessibility Mod Template by Happy Starfish
// (https://github.com/HappyStarfish/Accessibility-mod-template), licensed under CC BY 4.0
// (https://creativecommons.org/licenses/by/4.0/). Changed to load Prism on Windows and Linux inside Caves of Qud.
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace OccularMutation
{
    // The game retains one session on the UI thread. The standalone probe uses it once.
    // Prism is opened from the mod's Native folder, prism.dll on Windows and libprism.so on Linux, and its functions are
    // looked up by name in that copy, so neither platform depends on where the runtime searches for libraries.
    public sealed class SpeechProbe : IDisposable
    {
        private const int AlreadyInitialized = 15; // PrismError in prism.h 0.17.3 and 0.18.4
        public const string TestPhrase = "Occular Mutation speech check. Live and drink.";

        // Prism 0.18 added the last field. Prism 0.17.3, used on Windows, fills and reads only the fields before it.
        [StructLayout(LayoutKind.Sequential)]
        private struct PrismConfig
        {
            public byte Version;
            public IntPtr Registry;
            public IntPtr AvailabilityCallback;
            public IntPtr AvailabilityUserdata;
            public uint PollInterval;
            public uint DebounceSamples;
            public uint BackoffMax;
            public byte AutoPowerManage;
            public IntPtr AvailabilityBaselineCallback;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate PrismConfig ConfigInit();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr Init(ref PrismConfig config);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void ContextShutdown(IntPtr context);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr CreateBest(IntPtr context);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int BackendInitialize(IntPtr backend);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate IntPtr BackendName(IntPtr backend);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate int BackendOutput(IntPtr backend, byte[] text, [MarshalAs(UnmanagedType.U1)] bool interrupt);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void BackendFree(IntPtr backend);

        private static IntPtr library;
        private static ConfigInit prism_config_init;
        private static Init prism_init;
        private static ContextShutdown prism_shutdown;
        private static CreateBest prism_registry_create_best;
        private static BackendInitialize prism_backend_initialize;
        private static BackendName prism_backend_name;
        private static BackendOutput prism_backend_output;
        private static BackendFree prism_backend_free;

        internal static bool Linux => Environment.OSVersion.Platform == PlatformID.Unix;
        internal static string LibraryFile => Linux ? "libprism.so" : "prism.dll";

        // Opens Prism from the folder once. The library stays loaded until the game exits.
        public static void Load(string directory)
        {
            if (library != IntPtr.Zero) return;
            var handle = Open(Path.Combine(directory, LibraryFile));
            prism_config_init = Bind<ConfigInit>(handle, "prism_config_init");
            prism_init = Bind<Init>(handle, "prism_init");
            prism_shutdown = Bind<ContextShutdown>(handle, "prism_shutdown");
            prism_registry_create_best = Bind<CreateBest>(handle, "prism_registry_create_best");
            prism_backend_initialize = Bind<BackendInitialize>(handle, "prism_backend_initialize");
            prism_backend_name = Bind<BackendName>(handle, "prism_backend_name");
            prism_backend_output = Bind<BackendOutput>(handle, "prism_backend_output");
            prism_backend_free = Bind<BackendFree>(handle, "prism_backend_free");
            library = handle;
        }

        private IntPtr context;
        private IntPtr backend;
        public string Backend { get; private set; }

        public SpeechProbe()
        {
            if (library == IntPtr.Zero) throw new InvalidOperationException("Prism is not loaded.");
            var config = prism_config_init();
            context = prism_init(ref config);
            if (context == IntPtr.Zero)
                throw new InvalidOperationException("Prism could not create a context.");

            try
            {
                backend = prism_registry_create_best(context);
                if (backend == IntPtr.Zero)
                    throw new InvalidOperationException("Prism found no available speech backend.");

                int status = prism_backend_initialize(backend);
                if (status != 0 && status != AlreadyInitialized)
                    throw new InvalidOperationException("Prism backend initialization returned " + status);

                Backend = Marshal.PtrToStringAnsi(prism_backend_name(backend));
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public void Speak(string phrase, bool interrupt)
        {
            if (backend == IntPtr.Zero) throw new ObjectDisposedException(typeof(SpeechProbe).Name);
            int status = prism_backend_output(backend, Encoding.UTF8.GetBytes(phrase + "\0"), interrupt);
            if (status != 0) throw new InvalidOperationException(Backend + " returned output error " + status);
        }

        public void Dispose()
        {
            if (backend != IntPtr.Zero) prism_backend_free(backend);
            backend = IntPtr.Zero;
            if (context != IntPtr.Zero) prism_shutdown(context);
            context = IntPtr.Zero;
        }

        public static string Run(string directory, string phrase = TestPhrase)
        {
            Load(directory);
            using (var probe = new SpeechProbe())
            {
                probe.Speak(phrase, false);
                return probe.Backend;
            }
        }

        private static T Bind<T>(IntPtr handle, string name) where T : class
        {
            IntPtr address = Linux ? dlsym(handle, name) : GetProcAddress(handle, name);
            if (address == IntPtr.Zero) throw new EntryPointNotFoundException(name + " is missing from " + LibraryFile);
            return Marshal.GetDelegateForFunctionPointer(address, typeof(T)) as T;
        }

        private static IntPtr Open(string path)
        {
            if (Linux)
            {
                const int bindNow = 2;
                // The first call binds dlerror, which could clear the message dlopen leaves.
                dlerror();
                var handle = dlopen(path, bindNow);
                if (handle == IntPtr.Zero)
                {
                    string reason = Marshal.PtrToStringAnsi(dlerror());
                    if (string.IsNullOrEmpty(reason))
                        reason = File.Exists(path) ? "it needs glibc 2.34 or later, GLib and the D-Bus library" : "the file is missing";
                    throw new DllNotFoundException("Could not load " + path + ": " + reason);
                }
                return handle;
            }
            const uint alteredSearchPath = 8;
            var module = LoadLibraryExW(path, IntPtr.Zero, alteredSearchPath);
            if (module == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not load " + path);
            return module;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryExW(string path, IntPtr file, uint flags);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true, SetLastError = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, string name);
        [DllImport("libdl.so.2")]
        private static extern IntPtr dlopen(string path, int flags);
        [DllImport("libdl.so.2")]
        private static extern IntPtr dlsym(IntPtr handle, string name);
        [DllImport("libdl.so.2")]
        private static extern IntPtr dlerror();
    }
}
