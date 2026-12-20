namespace Example.RailwayValidation

open System
open System.Globalization

[<Measure>]
type ms

[<Measure>]
type hz

[<Struct>]
type Q15 = private Q15 of int16

[<RequireQualifiedAccess>]
module internal Q15 =
    let create (raw: int16) : Q15 = Q15 raw

    let satAdd (Q15 left) (Q15 right) : Q15 =
        let widened = int left + int right
        Q15(int16 (max -32768 (min 32767 widened)))

    let value (Q15 raw) : int16 = raw

[<Struct>]
type PositiveRate = private PositiveRate of float<hz>

[<RequireQualifiedAccess>]
module internal PositiveRate =
    let tryCreate (raw: float) : PositiveRate voption =
        if Double.IsFinite(raw) && raw > 0.0 then
            ValueSome(PositiveRate(raw * 1.0<hz>))
        else
            ValueNone

    let periodMs (PositiveRate rate) : float<ms> =
        1000.0<ms * hz> / rate

module internal Boundary =
    let normalizeText (raw: string | null) : string voption =
        match Option.ofNull raw with
        | None -> ValueNone
        | Some value ->
            let trimmed = value.Trim()
            if trimmed.Length = 0 then ValueNone else ValueSome trimmed

    let inline tryParseSpan<'T when 'T :> ISpanParsable<'T>> (span: ReadOnlySpan<char>) : 'T voption =
        match 'T.TryParse(span, CultureInfo.InvariantCulture) with
        | true, parsed -> ValueSome parsed
        | false, _ -> ValueNone

type SignalCommandDto =
    { Name: string | null
      SampleRateHz: string | null }

type ValidatedSignalCommand =
    { Name: string
      SampleRate: PositiveRate }
