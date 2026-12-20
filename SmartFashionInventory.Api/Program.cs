using SmartFashionInventory.Api;
using SmartFashionInventory.Api.Infrastructure;
using SmartFashionInventory.Api.Identity;

if (args.FirstOrDefault() == "db")
{
    return await DevelopmentDatabase.RunAsync(args);
}

if (args.FirstOrDefault() == "auth-admin")
{
    return await ManagerConsole.RunAsync(args);
}

if (args is ["showcase"])
    return OperatingSystem.IsWindows() ? await AcademicShowcase.RunAsync() : 2;

await ApiHost.Build(args).RunAsync();
return 0;
