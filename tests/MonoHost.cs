// Run the test assembly inside Tyranny's 64-bit Mono, isolated from the game process.
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

internal static class MonoHost
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibrary(string path);

    [DllImport("mono.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void mono_set_assemblies_path(string path);

    [DllImport("mono.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void mono_set_dirs(string lib, string etc);

    [DllImport("mono.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void mono_config_parse(string path);

    [DllImport("mono.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr mono_jit_init_version(string name, string version);

    [DllImport("mono.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr mono_domain_assembly_open(IntPtr domain, string fileName);

    [DllImport("mono.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int mono_jit_exec(IntPtr domain, IntPtr assembly, int argc,
        [MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.LPStr)] string[] argv);

    [DllImport("mono.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern void mono_jit_cleanup(IntPtr domain);

    public static int Main(string[] args)
    {
        string game = args[0];
        string bin = args[1];
        string tests = args[2];
        string mono = Path.Combine(game, @"Data\Mono");
        string managed = Path.Combine(game, @"Data\Managed");
        string core = Path.Combine(game, @"BepInEx\core");
        if (LoadLibrary(Path.Combine(mono, "mono.dll")) == IntPtr.Zero)
            throw new Win32Exception();

        mono_set_dirs(managed, Path.Combine(mono, "etc"));
        mono_set_assemblies_path(managed + ";" + core + ";" + bin);
        mono_config_parse(null);
        IntPtr domain = mono_jit_init_version("UnlimitedTraining.Tests", "v2.0.50727");
        if (domain == IntPtr.Zero)
            throw new InvalidOperationException("Could not initialize Mono.");

        try
        {
            IntPtr assembly = mono_domain_assembly_open(domain, tests);
            if (assembly == IntPtr.Zero)
                throw new InvalidOperationException("Could not load " + tests);
            return mono_jit_exec(domain, assembly, 1, new[] { tests });
        }
        finally
        {
            mono_jit_cleanup(domain);
        }
    }
}
