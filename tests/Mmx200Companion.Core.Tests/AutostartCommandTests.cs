using Mmx200Companion.Core.Settings;

namespace Mmx200Companion.Core.Tests;

public class AutostartCommandTests
{
    private const string Exe = @"C:\Program Files\MMX 200\Mmx200Companion.exe";

    [Fact]
    public void Command_is_the_path_in_quotes() =>
        Assert.Equal($"\"{Exe}\"", AutostartCommand.For(Exe));

    [Fact]
    public void Own_command_starts_this_exe() =>
        Assert.True(AutostartCommand.Starts(AutostartCommand.For(Exe), Exe));

    [Theory]
    [InlineData("\"c:\\program files\\mmx 200\\MMX200COMPANION.EXE\"")] // Windows ignores the case.
    [InlineData("\"C:\\Program Files\\MMX 200\\Mmx200Companion.exe\" --option")]
    [InlineData(" \"C:\\Program Files\\MMX 200\\Mmx200Companion.exe\"")]
    [InlineData("C:\\Program Files\\MMX 200\\Mmx200Companion.exe")]
    public void Other_ways_to_write_the_command_are_understood(string command) =>
        Assert.True(AutostartCommand.Starts(command, Exe));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("\"")]
    [InlineData("\"\"")]
    [InlineData("\"C:\\Old\\Mmx200Companion.exe\"")] // The app has been moved.
    [InlineData("\"C:\\Program Files\\MMX 200\\Mmx200Companion.exe")] // No closing quote.
    [InlineData("\"C:\\Program Files\\MMX 200\\Mmx200Companion.exe.old\"")]
    [InlineData("C:\\Other.exe \"C:\\Program Files\\MMX 200\\Mmx200Companion.exe\"")]
    public void Anything_else_does_not_start_this_exe(string? command) =>
        Assert.False(AutostartCommand.Starts(command, Exe));
}
