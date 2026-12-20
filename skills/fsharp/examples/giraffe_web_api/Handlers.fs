namespace Example.GiraffeWebApi

open System
open System.IO
open System.Text.RegularExpressions
open System.Threading
open System.Threading.Tasks
open Microsoft.AspNetCore.Http

type HealthPayload =
    { Status: string
      UtcNowIso: string }

type IClock =
    abstract UtcNowIso: unit -> string

module internal RouteSafety =
    let private slugRegex =
        Regex("^[a-z0-9][a-z0-9-]{0,62}$", RegexOptions.NonBacktracking ||| RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50.0))

    let tryValidateSlug (raw: string | null) : string voption =
        match Option.ofNull raw with
        | None -> ValueNone
        | Some candidate when slugRegex.IsMatch(candidate) -> ValueSome candidate
        | Some _ -> ValueNone

    let tryResolveUnderRoot (rootDir: string) (untrustedSegment: string | null) : string voption =
        match Option.ofNull untrustedSegment with
        | None -> ValueNone
        | Some decoded when decoded.Contains("..") || decoded.Contains('/') || decoded.Contains('\\') ->
            ValueNone
        | Some decoded ->
            let fullRoot = Path.GetFullPath(rootDir).TrimEnd(Path.DirectorySeparatorChar) + string Path.DirectorySeparatorChar
            let combined = Path.GetFullPath(Path.Combine(fullRoot, decoded))
            if combined.StartsWith(fullRoot, StringComparison.Ordinal) then
                ValueSome combined
            else
                ValueNone

module internal Handlers =
    let private supportedMediaType = "application/json"

    let supportsJsonMediaType (ctx: HttpContext) : bool =
        let headerValues = ctx.Request.Headers.Accept
        if headerValues.Count = 0 then
            true
        else
            let mutable ok = false
            for entry in headerValues do
                match Option.ofNull entry with
                | Some value when value.Contains(supportedMediaType, StringComparison.OrdinalIgnoreCase) || value.Contains("*/*", StringComparison.Ordinal) ->
                    ok <- true
                | _ -> ()
            ok

    let writeUnsupportedMediaType (ctx: HttpContext) : Task =
        ctx.Response.StatusCode <- 406
        ctx.Response.ContentType <- "text/plain; charset=utf-8"
        ctx.Response.WriteAsync("Unsupported response format requested.", ctx.RequestAborted)

    let health (clock: IClock) (ctx: HttpContext) : Task =
        task {
            if not (supportsJsonMediaType ctx) then
                do! writeUnsupportedMediaType ctx
            else
                let payload =
                    { Status = "ok"
                      UtcNowIso = clock.UtcNowIso() }
                ctx.Response.StatusCode <- StatusCodes.Status200OK
                ctx.Response.ContentType <- "application/json; charset=utf-8"
                do! System.Text.Json.JsonSerializer.SerializeAsync(ctx.Response.Body, payload, cancellationToken = ctx.RequestAborted)
        }

    let authorizeAdmin (ctx: HttpContext) (next: HttpContext -> Task) : Task =
        let isAuthenticated =
            match Option.ofNull ctx.User.Identity with
            | Some identity -> identity.IsAuthenticated
            | None -> false

        if isAuthenticated && ctx.User.IsInRole("Admin") then
            next ctx
        else
            ctx.Response.StatusCode <- StatusCodes.Status403Forbidden
            ctx.Response.ContentType <- "text/plain; charset=utf-8"
            ctx.Response.WriteAsync("Forbidden.", ctx.RequestAborted)
