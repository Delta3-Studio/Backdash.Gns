using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

[SuppressMessage("ReSharper", "UnusedMember.Local")]
class MainBuild : NukeBuild
{
    [Parameter("Configuration to build - Default is 'Debug' (local) or 'Release' (server)")]
    readonly Configuration Configuration =
        IsLocalBuild ? Configuration.Debug : Configuration.Release;

    [Parameter(List = false)] readonly bool DotnetRunningInContainer;

    [Parameter("Don't open the coverage report")]
    readonly bool NoBrowse;

    [Solution] readonly Solution Solution;
    [Parameter] readonly string TestResultFile = "test_result.xml";

    static AbsolutePath CoverageFiles => RootDirectory / "**" / "coverage.cobertura.xml";
    static AbsolutePath TestReportDirectory => RootDirectory / "TestReport";

    static readonly string[] cleanPaths = ["Backdash.Gns", "tests", "samples"];

    Target Clean => _ => _
        .Description("Clean project directories")
        .Executes(() => cleanPaths.Select(path => RootDirectory / path)
            .SelectMany(dir => dir
                .GlobDirectories("**/bin", "**/obj", "**/TestResults"))
            .Append(TestReportDirectory)
            .ForEach(x => x.DeleteDirectory()));

    Target Restore => _ => _
        .Description("Run dotnet restore in every project")
        .DependsOn(Clean)
        .Executes(() => DotNetRestore(s => s.SetProjectFile(Solution)));

    IReadOnlyCollection<Output> BuildProj(AbsolutePath project, Configuration configuration) =>
        DotNetBuild(s => s
            .SetProjectFile(project)
            .SetConfiguration(configuration)
            .EnableNoLogo()
            .EnableNoRestore()
            .SetProperty("UseSharedCompilation", false)
            .AddProcessAdditionalArguments("/nodeReuse:false"));

    Target Build => _ => _
        .Description("Builds library, tests and samples")
        .DependsOn(Restore)
        .Executes(() => BuildProj(Solution, Configuration));

    Target Lint => _ => _
        .Description("Check for codebase formatting and analyzers")
        .DependsOn(Build)
        .Executes(() => DotNetFormat(c => c
            .EnableNoRestore()
            .EnableVerifyNoChanges()
            .SetProject(Solution)));

    Target Format => _ => _
        .Description("Try fix codebase formatting and analyzers")
        .DependsOn(Build)
        .Executes(() => DotNetFormat(c => c
            .EnableNoRestore()
            .SetProject(Solution)));

    Target PreCommit => _ => _
        .Description("Run Format and Tests")
        .DependsOn(Format)
        .Triggers(Test);

    Target Test => _ => _
        .Description("Run tests with coverage")
        .DependsOn(Build)
        .Executes(() => DotNetTest(s => s
            .SetProjectFile(Solution)
            .SetConfiguration(Configuration)
            .SetVerbosity(DotNetVerbosity.minimal)
            .EnableNoBuild()
            .EnableNoRestore()
            .SetLoggers($"trx;LogFileName={TestResultFile}")
            .SetSettingsFile(RootDirectory / "coverlet.runsettings")
        ))
        .Executes(() =>
        {
            ReportGenerator(r => r
                .SetReports(CoverageFiles)
                .SetTargetDirectory(TestReportDirectory)
                .SetReportTypes(ReportTypes.TextSummary));
            (TestReportDirectory / "Summary.txt")
                .ReadAllLines()
                .ForEach(l => Console.WriteLine(l));
        });

    Target GenerateReport => _ => _
        .Description("Generate test coverage report")
        .After(Test)
        .OnlyWhenDynamic(() => CoverageFiles.GlobFiles().Any())
        .Executes(() =>
            ReportGenerator(r => r
                .SetReports(CoverageFiles)
                .SetTargetDirectory(TestReportDirectory)
                .SetReportTypes(
                    ReportTypes.Html,
                    ReportTypes.Clover,
                    ReportTypes.Cobertura,
                    ReportTypes.MarkdownSummary
                )));

    Target BrowseReport => _ => _
        .Description("Open coverage report")
        .OnlyWhenStatic(() => !NoBrowse && !DotnetRunningInContainer)
        .After(GenerateReport)
        .Unlisted()
        .Executes(() =>
        {
            var path = TestReportDirectory / "index.htm";
            OpenBrowser(path);
        });

    Target Report => _ => _
        .Description("Run tests and generate coverage report")
        .DependsOn(Test)
        .Triggers(GenerateReport, BrowseReport);

    Target UpdateTools => _ => _
        .Description("Update all project .NET tools")
        .Executes(UpdateLocalTools);

    public static int Main() => Execute<MainBuild>();

    protected override void OnBuildInitialized() =>
        DotNetToolRestore(c => c.DisableProcessOutputLogging());

    protected override void OnBuildFinished()
    {
        try
        {
            DotNet("build-server shutdown");
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failure shutting build server down");
        }
    }
}
