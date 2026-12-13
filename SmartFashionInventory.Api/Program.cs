using SmartFashionInventory.Api;
using SmartFashionInventory.Api.Infrastructure;

if (args.FirstOrDefault() == "db")
{
    return await DevelopmentDatabase.RunAsync(args);
}

await ApiHost.Build(args).RunAsync();
return 0;
