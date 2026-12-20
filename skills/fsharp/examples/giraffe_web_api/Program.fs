namespace Example.GiraffeWebApi

open System
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection
open Microsoft.Extensions.Hosting

type internal SystemClock() =
    interface IClock with
        member _.UtcNowIso() = DateTimeOffset.UtcNow.ToString("O")

module Program =
    let private maxBodyBytes = 1024L * 1024L

    [<EntryPoint>]
    let main (args: string[]) : int =
        let builder = WebApplication.CreateBuilder(args)

        builder.Host.UseDefaultServiceProvider(fun options ->
            options.ValidateOnBuild <- true
            options.ValidateScopes <- true)
        |> ignore

        builder.WebHost.ConfigureKestrel(fun options ->
            options.Limits.MaxRequestBodySize <- Nullable<int64>(maxBodyBytes))
        |> ignore

        builder.Services.AddSingleton<IClock, SystemClock>() |> ignore

        let app = builder.Build()
        let clock = app.Services.GetRequiredService<IClock>()

        app.UseAuthentication() |> ignore
        app.UseAuthorization() |> ignore

        app.MapGet("/health", RequestDelegate(fun ctx -> Handlers.health clock ctx))
        |> ignore

        app.MapGet("/admin/ping", RequestDelegate(fun ctx ->
            Handlers.authorizeAdmin ctx (fun authorized -> Handlers.health clock authorized)))
        |> ignore

        app.Run()
        0
