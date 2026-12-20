namespace Example.RailwayValidation

open System
open System.Collections.Generic

[<Struct>]
type SyncResultBuilder =
    member inline _.Return(value: 'T) : Result<'T, 'E> = Ok value

    member inline _.ReturnFrom(result: Result<'T, 'E>) : Result<'T, 'E> = result

    member inline _.Bind
        (input: Result<'T, 'E>, [<InlineIfLambda>] binder: 'T -> Result<'U, 'E>)
        : Result<'U, 'E> =
        match input with
        | Ok value -> binder value
        | Error err -> Error err

    member inline _.BindReturn
        (input: Result<'T, 'E>, [<InlineIfLambda>] mapper: 'T -> 'U)
        : Result<'U, 'E> =
        match input with
        | Ok value -> Ok(mapper value)
        | Error err -> Error err

    member inline _.Delay([<InlineIfLambda>] factory: unit -> Result<'T, 'E>) : Result<'T, 'E> =
        factory ()

    member inline _.Using
        (resource: 'T when 'T :> IDisposable, [<InlineIfLambda>] binder: 'T -> Result<'U, 'E>)
        : Result<'U, 'E> =
        try
            binder resource
        finally
            if not (obj.ReferenceEquals(resource, null)) then
                resource.Dispose()

[<RequireQualifiedAccess>]
module Validation =
    let validateCommand (dto: SignalCommandDto) : Result<ValidatedSignalCommand, IReadOnlyList<string>> =
        let collected = ResizeArray<string>()

        let nameOpt =
            match Boundary.normalizeText dto.Name with
            | ValueSome value -> Some value
            | ValueNone ->
                collected.Add("Name must be non-empty.")
                None

        let rateOpt =
            match Boundary.normalizeText dto.SampleRateHz with
            | ValueNone ->
                collected.Add("SampleRateHz must be provided.")
                None
            | ValueSome text ->
                match Boundary.tryParseSpan<float> (text.AsSpan()) with
                | ValueNone ->
                    collected.Add("SampleRateHz must be a valid number.")
                    None
                | ValueSome parsed ->
                    match PositiveRate.tryCreate parsed with
                    | ValueSome rate -> Some rate
                    | ValueNone ->
                        collected.Add("SampleRateHz must be finite and positive.")
                        None

        match nameOpt, rateOpt with
        | Some name, Some rate when collected.Count = 0 ->
            Ok { Name = name; SampleRate = rate }
        | _ ->
            Error(collected.ToArray() :> IReadOnlyList<string>)

    let validateBatch (items: SignalCommandDto seq) : Result<IReadOnlyList<ValidatedSignalCommand>, IReadOnlyList<string>> =
        let valid = ResizeArray<ValidatedSignalCommand>()
        let failures = ResizeArray<string>()

        for item in items do
            match validateCommand item with
            | Ok cmd -> valid.Add(cmd)
            | Error fieldErrors -> failures.AddRange(fieldErrors)

        if failures.Count = 0 then
            Ok(valid.ToArray() :> IReadOnlyList<ValidatedSignalCommand>)
        else
            Error(failures.ToArray() :> IReadOnlyList<string>)
