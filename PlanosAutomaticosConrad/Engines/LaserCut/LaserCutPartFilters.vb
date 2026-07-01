Option Strict Off

Imports System.Linq
Imports System.Text.RegularExpressions

Public NotInheritable Class LaserCutPartFilters
    Public Const CategoryScrew As String = "Tornillo"
    Public Const CategoryNut As String = "Tuerca"
    Public Const CategoryWasher As String = "Arandela"
    Public Const CategoryCommercial As String = "Elemento comercial"

    Public Shared ReadOnly ExcludeKeywords As String() = {
        "skf", "nut", "2026", "2026_02", "screw", "duin", "iso", "bolt", "whaser", "washer",
        "snl", "sleeve", "22210", "22211", "22212", "fnl", "motor", "prensa", "estopada", "tornillo",
        "tuerca", "arandela", "fag", "arand", "remache", "rivet", "pasador", "pin"
    }

    Private Shared ReadOnly ScrewKeywords As String() = {"tornillo", "screw", "bolt", "torn_", "tc_"}
    Private Shared ReadOnly NutKeywords As String() = {"tuerca", "nut", "hexnut", "hex_nut"}
    Private Shared ReadOnly WasherKeywords As String() = {"arandela", "arand", "washer", "whaser", "spring_washer"}
    Private Shared ReadOnly CommercialKeywords As String() = {
        "skf", "fag", "snl", "fnl", "sleeve", "22210", "22211", "22212",
        "motor", "prensa", "estopada", "duin", "2026", "2026_02", "remache", "rivet", "pasador"
    }

    Private Shared ReadOnly MetricSpecRegex As New Regex(
        "M\s*(\d+(?:[.,]\d+)?)(?:\s*[xX]\s*(\d+(?:[.,]\d+)?))?",
        RegexOptions.Compiled Or RegexOptions.CultureInvariant)
    Private Shared ReadOnly IsoSpecRegex As New Regex(
        "ISO\s*[-_]?\s*(\d+)",
        RegexOptions.Compiled Or RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant)
    Private Shared ReadOnly DinSpecRegex As New Regex(
        "DIN\s*[-_]?\s*(\d+)",
        RegexOptions.Compiled Or RegexOptions.IgnoreCase Or RegexOptions.CultureInvariant)

    Private Sub New()
    End Sub

    Public Shared Function ShouldExcludeFile(filePath As String) As Boolean
        Return ClassifyHardwareCategory(filePath) IsNot Nothing
    End Function

    Public Shared Function ClassifyHardwareCategory(filePath As String) As String
        If String.IsNullOrWhiteSpace(filePath) Then Return Nothing
        Dim baseName As String = IO.Path.GetFileNameWithoutExtension(filePath).ToLowerInvariant()

        If WasherKeywords.Any(Function(k) baseName.Contains(k)) Then Return CategoryWasher
        If NutKeywords.Any(Function(k) baseName.Contains(k)) Then Return CategoryNut
        If ScrewKeywords.Any(Function(k) baseName.Contains(k)) Then Return CategoryScrew
        If CommercialKeywords.Any(Function(k) baseName.Contains(k)) Then Return CategoryCommercial
        If baseName.Contains("iso") OrElse baseName.Contains("din") Then
            If MetricSpecRegex.IsMatch(baseName) OrElse IsoSpecRegex.IsMatch(baseName) OrElse DinSpecRegex.IsMatch(baseName) Then
                Return CategoryScrew
            End If
            Return CategoryCommercial
        End If
        If ExcludeKeywords.Any(Function(k) baseName.Contains(k)) Then Return CategoryCommercial
        Return Nothing
    End Function

  Public Shared Function FindMatchingExcludeKeyword(filePath As String, keywords As IEnumerable(Of String)) As String
        If String.IsNullOrWhiteSpace(filePath) Then Return Nothing
        Dim baseName As String = IO.Path.GetFileNameWithoutExtension(filePath)
        If String.IsNullOrWhiteSpace(baseName) Then Return Nothing

        Dim normalized As String = baseName.ToLowerInvariant()
        For Each kw In If(keywords, Enumerable.Empty(Of String)())
            If String.IsNullOrWhiteSpace(kw) Then Continue For
            Dim token As String = kw.Trim().ToLowerInvariant()
            If token.Length = 0 Then Continue For
            If normalized.Contains(token) Then Return kw.Trim()
        Next

        Return Nothing
    End Function

    ''' <summary>Desmarca piezas cuyo nombre contiene alguna palabra tabú (sigue visible en la tabla).</summary>
    Public Shared Function ApplyIncludeFilters(pieces As IList(Of LaserCutPieceInfo),
                                             keywords As IEnumerable(Of String),
                                             Optional log As Action(Of String) = Nothing) As Integer
        If pieces Is Nothing OrElse pieces.Count = 0 Then Return 0

        Dim unchecked As Integer = 0
        For Each piece In pieces
            If piece Is Nothing Then Continue For

            Dim match As String = FindMatchingExcludeKeyword(piece.FilePath, keywords)
            If String.IsNullOrWhiteSpace(match) Then Continue For

            piece.Include = False
            Dim note As String = "Excluida por filtro: " & match
            If String.IsNullOrWhiteSpace(piece.Notes) Then
                piece.Notes = note
            ElseIf piece.Notes.IndexOf(note, StringComparison.OrdinalIgnoreCase) < 0 Then
                piece.Notes = piece.Notes & " | " & note
            End If

            unchecked += 1
            If log IsNot Nothing Then
                log("[LASER][FILTER][UNCHECK] file=" & piece.FileName & " keyword=" & match)
            End If
        Next

        Return unchecked
    End Function

    Public Shared Function TryParseSizeSpec(filePath As String) As String
        If String.IsNullOrWhiteSpace(filePath) Then Return ""
        Dim baseName As String = IO.Path.GetFileNameWithoutExtension(filePath)
        If String.IsNullOrWhiteSpace(baseName) Then Return ""

        Dim parts As New List(Of String)()
        Dim m = MetricSpecRegex.Match(baseName)
        If m.Success Then
            Dim dia = m.Groups(1).Value.Replace(","c, "."c)
            If m.Groups(2).Success AndAlso Not String.IsNullOrWhiteSpace(m.Groups(2).Value) Then
                parts.Add("M" & dia & "x" & m.Groups(2).Value.Replace(","c, "."c))
            Else
                parts.Add("M" & dia)
            End If
        End If

        Dim iso = IsoSpecRegex.Match(baseName)
        If iso.Success Then parts.Add("ISO " & iso.Groups(1).Value)

        Dim din = DinSpecRegex.Match(baseName)
        If din.Success Then parts.Add("DIN " & din.Groups(1).Value)

        Return String.Join(" | ", parts.Distinct(StringComparer.OrdinalIgnoreCase))
    End Function
End Class
