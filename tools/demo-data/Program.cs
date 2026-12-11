using Tecnova.DemoData;

if (args is not ["--demo-sample"] ||
    new[] { "ASPNETCORE_ENVIRONMENT", "DOTNET_ENVIRONMENT" }.Any(name =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value && value != "Demo"))
{
    Console.Error.WriteLine("La generación requiere una selección explícita de muestra y un entorno exclusivamente Demo.");
    return 2;
}

try
{
    await DemoSample.CreateAsync(Directory.GetCurrentDirectory());
    Console.WriteLine("Muestra Demo: 300 tickets, 900 comentarios y tres cuentas en artifacts/helpdesk-sample/helpdesk.sqlite.");
    return 0;
}
catch (IOException)
{
    Console.Error.WriteLine("No se creó la muestra: verifica que el directorio QA sea propio y no contenga SQLite o marcadores previos.");
    return 1;
}
