Option Strict Off

Imports SolidEdgeDraft

Public NotInheritable Class DimCoreSheetAreaService
    Private Sub New()
    End Sub

    Public Shared Function TryGetSheetWorkArea(sheet As Sheet, log As Action(Of String)) As BoundingBox2D
        Dim box As New BoundingBox2D With {.MinX = 0R, .MinY = 0R, .MaxX = 0.297R, .MaxY = 0.21R}
        If sheet Is Nothing Then Return box

        Try
            Dim setup = sheet.SheetSetup
            If setup IsNot Nothing Then
                box.MaxX = setup.SheetWidth
                box.MaxY = setup.SheetHeight
            End If
        Catch ex As Exception
            log?.Invoke("[DIMCORE][USABLE_AREA][WARN] SheetSetup: " & ex.Message)
        End Try

        Return box
    End Function
End Class
