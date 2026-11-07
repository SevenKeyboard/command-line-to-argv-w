# CommandLineToArgvW

A small Windows 10+ C# wrapper for [CommandLineToArgvW](https://learn.microsoft.com/en-us/windows/win32/api/shellapi/nf-shellapi-commandlinetoargvw). Targets .NET 10; supports x64, x86 and NativeAOT.

~~~csharp
using SevenKeyboard;

if (CommandLineToArgvW.TryGet("app.exe \"two words\" \"\"", out string[] arguments))
    Console.WriteLine(arguments.Length); // 3
~~~

Version 2.0.0 separates success from the output: native failure returns false with an empty array. A null input throws ArgumentNullException. Native parsing is preserved: leading whitespace produces an empty first argument, an embedded NUL ends the input, and empty input (also TryGet(out arguments)) preserves the native executable-path behavior.

Reference [the library project](src/SevenKeyboard.CommandLineToArgvW/SevenKeyboard.CommandLineToArgvW.csproj). Run the independent native comparison smoke checks with:

~~~powershell
dotnet run --project tests/CommandLineToArgvW.Smoke -c Release
~~~

The Unlicense.
