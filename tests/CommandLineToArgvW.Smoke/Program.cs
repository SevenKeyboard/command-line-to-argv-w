using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SevenKeyboard;

internal static unsafe class Program
{
    private static delegate* unmanaged[Stdcall]<char*, int*, char**> nativeParse;
    private static delegate* unmanaged[Stdcall]<nint, nint> nativeFree;
    private static int comparisons;

    private static int Main()
    {
        nint shell32 = 0;
        nint kernel32 = 0;
        try
        {
            // Independent oracle: resolve system exports and pass pinned UTF-16 directly.
            shell32 = NativeLibrary.Load(Path.Combine(Environment.SystemDirectory, "shell32.dll"));
            kernel32 = NativeLibrary.Load(Path.Combine(Environment.SystemDirectory, "kernel32.dll"));
            nativeParse = (delegate* unmanaged[Stdcall]<char*, int*, char**>)NativeLibrary.GetExport(shell32, "CommandLineToArgvW");
            nativeFree = (delegate* unmanaged[Stdcall]<nint, nint>)NativeLibrary.GetExport(kernel32, "LocalFree");

            CheckExamples();
            CheckGeneratedInputs();
            CheckDefaultAndNull();

            Console.WriteLine($"PASS: {comparisons} native comparisons; default/null contracts; " +
                $"{RuntimeInformation.ProcessArchitecture}; dynamic code: {RuntimeFeature.IsDynamicCodeSupported}.");
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
        finally
        {
            if (kernel32 != 0)
                NativeLibrary.Free(kernel32);
            if (shell32 != 0)
                NativeLibrary.Free(shell32);
        }
    }

    private static void CheckExamples()
    {
        Check("empty input", "");
        Check("program", "app.exe", ["app.exe"]);
        Check("separate arguments", "app.exe one two", ["app.exe", "one", "two"]);
        Check("quoted program", "\"C:\\Program Files\\app.exe\" one", ["C:\\Program Files\\app.exe", "one"]);
        Check("empty arguments", "app.exe \"\" \"\" tail", ["app.exe", "", "", "tail"]);
        Check("quoted spaces", "app.exe \"two words\" tail", ["app.exe", "two words", "tail"]);
        Check("adjacent segments", "app.exe a\"b c\"d", ["app.exe", "ab cd"]);
        Check("unmatched quote", "app.exe \"two words", ["app.exe", "two words"]);
        Check("literal quote", """app.exe a\"b""", ["app.exe", "a\"b"]);
        Check("ordinary backslashes", @"app.exe C:\one\two\", ["app.exe", @"C:\one\two\"]);
        Check("leading spaces", "  app.exe one", ["", "app.exe", "one"]);
        Check("leading tab", "\tapp.exe\tone", ["", "app.exe", "one"]);
        Check("only whitespace", " \t ", [""]);
        Check("trailing whitespace", "app.exe one \t ", ["app.exe", "one"]);
        Check("empty program", "\"\" one", ["", "one"]);
        Check("Unicode", "app.exe \"한글 日本語\" Ελληνικά 😀", ["app.exe", "한글 日本語", "Ελληνικά", "😀"]);
        Check("quoted tab", "app.exe \"a\tb\"", ["app.exe", "a\tb"]);
        Check("CR and LF", "app.exe a\rb\nc", ["app.exe", "a\rb\nc"]);
        Check("embedded NUL", "app.exe one\0 two", ["app.exe", "one"]);
        Check("NUL in quotes", "app.exe \"a\0b\" tail", ["app.exe", "a"]);
        Check("initial NUL", "\0ignored");
        Check("unpaired UTF-16", "app.exe \uD800 \uDC00", ["app.exe", "\uD800", "\uDC00"]);
        Check("long argument", "app.exe \"" + new string('한', 40000) + "\"", ["app.exe", new string('한', 40000)]);

        // Exercise odd/even backslashes, consecutive quotes and argv[0]'s distinct rules.
        for (int slashCount = 0; slashCount <= 8; slashCount++)
        {
            for (int quoteCount = 1; quoteCount <= 6; quoteCount++)
            {
                string input = "a" + new string('\\', slashCount) + new string('"', quoteCount) + "b c";
                Check($"slashes {slashCount}, quotes {quoteCount}, program", input);
                Check($"slashes {slashCount}, quotes {quoteCount}, argument", "app.exe " + input);
            }
        }
    }

    private static void CheckGeneratedInputs()
    {
        char[] alphabet = ['a', ' ', '\t', '\\', '"', '\0'];
        int combinations = 1;
        for (int length = 1; length <= 5; length++)
        {
            combinations *= alphabet.Length;
            for (int value = 0; value < combinations; value++)
            {
                int remaining = value;
                char[] characters = new char[length];
                for (int i = 0; i < characters.Length; i++)
                {
                    characters[i] = alphabet[remaining % alphabet.Length];
                    remaining /= alphabet.Length;
                }

                string input = new string(characters);
                Check($"generated program {length}/{value}", input);
                Check($"generated argument {length}/{value}", "app.exe " + input);
            }
        }

        Random random = new Random(73);
        char[] extendedAlphabet = ['a', ' ', '\t', '\r', '\n', '\\', '"', '\0', '한', '本', '\uD83D', '\uDE00'];
        for (int sample = 0; sample < 256; sample++)
        {
            char[] characters = new char[random.Next(1, 257)];
            for (int i = 0; i < characters.Length; i++)
                characters[i] = extendedAlphabet[random.Next(extendedAlphabet.Length)];

            Check($"random input {sample}", new string(characters));
        }
    }

    private static void CheckDefaultAndNull()
    {
        if (!CommandLineToArgvW.TryGet(out string[] arguments))
            throw new InvalidOperationException("Default input failed.");

        if (!TryReadNative("", out string[] expected))
            throw new InvalidOperationException("Native empty input failed.");

        AssertEqual("default overload", expected, arguments);

        try
        {
            CommandLineToArgvW.TryGet(null!, out _);
        }
        catch (ArgumentNullException exception) when (exception.ParamName == "commandLine")
        {
            return;
        }

        throw new InvalidOperationException("Null must throw ArgumentNullException for commandLine.");
    }

    private static void Check(string name, string commandLine, string[]? expected = null)
    {
        bool nativeSuccess = TryReadNative(commandLine, out string[] nativeArguments);
        string[] arguments = ["previous output"];
        bool success = CommandLineToArgvW.TryGet(commandLine, out arguments);
        if (success != nativeSuccess)
            throw new InvalidOperationException($"{name}: native and managed success differ.");
        if (!success && arguments.Length != 0)
            throw new InvalidOperationException($"{name}: failure must clear the output.");

        AssertEqual(name, nativeArguments, arguments);
        if (expected is not null)
            AssertEqual(name + " fixed expectation", expected, arguments);

        comparisons++;
    }

    private static bool TryReadNative(string commandLine, out string[] arguments)
    {
        arguments = Array.Empty<string>();
        fixed (char* input = commandLine)
        {
            int count = 0;
            char** argv = nativeParse(input, &count);
            if (argv == null)
                return false;

            try
            {
                arguments = new string[count];
                for (int i = 0; i < count; i++)
                    arguments[i] = new string(argv[i]);

                return true;
            }
            finally
            {
                if (nativeFree((nint)argv) != 0)
                    throw new InvalidOperationException("The native oracle could not free its argument block.");
            }
        }
    }

    private static void AssertEqual(string name, string[] expected, string[] actual)
    {
        if (!expected.SequenceEqual(actual, StringComparer.Ordinal))
            throw new InvalidOperationException($"{name}: expected {Format(expected)}, got {Format(actual)}.");
    }

    private static string Format(string[] arguments) =>
        "[" + string.Join(", ", arguments.Select(argument => "\"" + argument
            .Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\0", "\\0")
            .Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t") + "\"")) + "]";
}
