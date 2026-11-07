//==============================================================
// CommandLineToArgvW — Wrapper for shellapi.h CommandLineToArgvW
//
// GitHub: https://github.com/SevenKeyboard/command-line-to-argv-w
// Author: SevenKeyboard Ltd. (2026)
// License: The Unlicense
//
// Documentation / References:
//   CommandLineToArgvW function (shellapi.h):
//     https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-commandlinetoargvw
//==============================================================

using System;
using System.Runtime.InteropServices;

namespace SevenKeyboard
{
    public static partial class CommandLineToArgvW
    {
        // The original default passes an empty string directly to the Windows parser.
        public static bool TryGet(out string[] arguments) => TryGet("", out arguments);

        public static bool TryGet(string commandLine, out string[] arguments)
        {
            ArgumentNullException.ThrowIfNull(commandLine);
            arguments = Array.Empty<string>();

            IntPtr argv = ParseCommandLine(commandLine, out int count);
            if (argv == IntPtr.Zero)
                return false;

            try
            {
                string[] parsedArguments = new string[count];
                for (int i = 0; i < count; i++)
                {
                    IntPtr argument = Marshal.ReadIntPtr(argv, i * IntPtr.Size);
                    parsedArguments[i] = Marshal.PtrToStringUni(argument)!;
                }

                arguments = parsedArguments;
                return true;
            }
            finally
            {
                LocalFree(argv);
            }
        }

        [LibraryImport("shell32.dll", EntryPoint = "CommandLineToArgvW", StringMarshalling = StringMarshalling.Utf16)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static partial IntPtr ParseCommandLine(string commandLine, out int count);

        [LibraryImport("kernel32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        private static partial IntPtr LocalFree(IntPtr memory);
    }
}
