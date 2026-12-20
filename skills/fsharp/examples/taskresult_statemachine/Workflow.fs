namespace Example.TaskResultWorkflow

open System
open System.Threading
open System.Threading.Tasks

type WorkflowError =
    | InvalidCorrelationId
    | InvalidRange
    | RecordNotFound
    | Cancelled

type ByteRange =
    { Start: int64
      EndInclusive: int64 }

type WorkRequest =
    { RawCorrelationId: string | null
      From: Nullable<int64>
      To: Nullable<int64> }

type WorkRecord =
    { Id: Guid
      Range: ByteRange
      Label: string }

[<RequireQualifiedAccess>]
module internal Parsing =
    let tryToGuid (raw: string | null) : Result<Guid, WorkflowError> =
        match Option.ofNull raw with
        | None -> Error InvalidCorrelationId
        | Some text ->
            match Guid.TryParse(text.Trim()) with
            | true, value -> Ok value
            | false, _ -> Error InvalidCorrelationId

    let tryReadRange (fromVal: Nullable<int64>) (toVal: Nullable<int64>) : Result<ByteRange, WorkflowError> =
        if not fromVal.HasValue || not toVal.HasValue then
            Error InvalidRange
        else
            let startPos = fromVal.Value
            let endPos = toVal.Value
            if startPos < 0L || endPos < startPos then
                Error InvalidRange
            else
                Ok { Start = startPos; EndInclusive = endPos }

module Workflow =
    let executeAsync
        (lookupLabel: Guid -> CancellationToken -> Task<string | null>)
        (request: WorkRequest)
        (ct: CancellationToken)
        : Task<Result<WorkRecord, WorkflowError>> =
        task {
            if ct.IsCancellationRequested then
                return Error Cancelled
            else
                match Parsing.tryToGuid request.RawCorrelationId, Parsing.tryReadRange request.From request.To with
                | Error err, _ -> return Error err
                | _, Error err -> return Error err
                | Ok id, Ok range ->
                    let! rawLabel = lookupLabel id ct
                    match Option.ofNull rawLabel with
                    | None -> return Error RecordNotFound
                    | Some label ->
                        return Ok { Id = id; Range = range; Label = label }
        }
