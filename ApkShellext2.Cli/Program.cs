using System.CommandLine;
using ApkShellext2.Cli;

RootCommand root = new("Reads Android, iOS and Windows app packages: details, icons, CSV, manifests and renames.");
foreach (Command command in PackageCommands.All()) root.Subcommands.Add(command);
root.Subcommands.Add(AdbCommands.Build());
root.Subcommands.Add(Share.Build());
root.Subcommands.Add(Repair.Build());
Console.OutputEncoding = System.Text.Encoding.UTF8;
return root.Parse(args).Invoke();
