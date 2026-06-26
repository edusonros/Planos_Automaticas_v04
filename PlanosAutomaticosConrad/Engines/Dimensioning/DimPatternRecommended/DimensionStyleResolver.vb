Option Strict Off

Imports System.Collections.Generic
Imports System.Globalization
Imports SolidEdgeDraft
Imports SolidEdgeFrameworkSupport

Friend NotInheritable Class DimensionStyleResolver
    Private Sub New()
    End Sub

    Public Shared Function ResolveDimensionStyle(draft As DraftDocument, styleName As String, log As Object) As Object
        If draft Is Nothing OrElse String.IsNullOrWhiteSpace(styleName) Then Return Nothing

        Dim styles As Object = Nothing
        Try
            styles = CallByName(draft, "DimensionStyles", CallType.Get)
        Catch
            styles = Nothing
        End Try
        If styles Is Nothing Then Return Nothing

        Return FindStyleByName(styles, styleName)
    End Function

    Public Shared Function ApplyDimensionStyle(dimObj As Dimension, resolvedStyle As Object, log As Object) As Boolean
        If dimObj Is Nothing OrElse resolvedStyle Is Nothing Then Return False

        Dim styleName As String = ""
        Dim actualType As String = TypeName(resolvedStyle)
        Try
            styleName = Convert.ToString(CallByName(resolvedStyle, "Name", CallType.Get), CultureInfo.InvariantCulture)
        Catch
            styleName = ""
        End Try

        LogMessage(log, "[DIM][POST][STYLE_APPLY_MODE] mode=dimstyle_override_or_color_fallback")
        LogMessage(log, "[DIM][POST][STYLE_APPLY_EXPECTED_TYPE] target=Dimension.Style expected=DimStyle received=" & actualType & " sdk=SolidEdgeFrameworkSupport~Dimension~Style.html")

        Dim dimStyle As Object = Nothing
        Try
            dimStyle = CallByName(dimObj, "Style", CallType.Get)
        Catch ex As Exception
            LogMessage(log, "[DIM][POST][STYLE_APPLY_FALLBACK] reason=dimension_style_get_failed message=" & OneLine(ex.Message))
            dimStyle = Nothing
        End Try

        If dimStyle IsNot Nothing Then
            Try
                CallByName(dimStyle, "UseActiveStyle", CallType.Method)
                LogMessage(log, "[DIM][POST][STYLE_APPLY_OK] mode=DimStyle.UseActiveStyle style=" & styleName)
                Return True
            Catch ex As Exception
                LogMessage(log, "[DIM][POST][STYLE_APPLY_FALLBACK] mode=DimStyle.UseActiveStyle message=" & OneLine(ex.Message))
                Return True
            End Try
        End If

        Try
            Dim colorProps As String() = {"DrivingColor", "DrivenColor", "Color", "LineColor", "TextColor", "ForeColor", "DimensionLineColor", "ExtensionLineColor", "ProjectionLineColor", "WitnessLineColor", "TerminatorColor", "FontColor"}
            For Each propName In colorProps
                Try
                    Dim value = CallByName(resolvedStyle, propName, CallType.Get)
                    CallByName(dimObj, propName, CallType.Let, value)
                    LogMessage(log, "[DIM][POST][STYLE_APPLY_FALLBACK] mode=color_property property=" & propName)
                    LogMessage(log, "[DIM][POST][STYLE_APPLY_OK] mode=color_property style=" & styleName)
                    Return True
                Catch
                End Try
            Next
        Catch
        End Try

        If String.IsNullOrWhiteSpace(styleName) Then Return False

        Try
            CallByName(dimObj, "StyleName", CallType.Let, styleName)
            LogMessage(log, "[DIM][POST][STYLE_APPLY_OK] mode=StyleName style=" & styleName)
            Return True
        Catch ex As Exception
            LogMessage(log, "[DIM][POST][STYLE_APPLY_FALLBACK] mode=StyleName message=" & OneLine(ex.Message))
        End Try

        Return False
    End Function

    Private Shared Sub LogMessage(log As Object, message As String)
        If log Is Nothing Then Return
        Try
            Dim action = TryCast(log, Action(Of String))
            If action IsNot Nothing Then
                action.Invoke(message)
                Return
            End If
        Catch
        End Try
        Try : CallByName(log, "Invoke", CallType.Method, message) : Catch : End Try
    End Sub

    Private Shared Function OneLine(value As String) As String
        Return If(value, "").Replace(vbCr, " ").Replace(vbLf, " ")
    End Function

    Private Shared Function FindStyleByName(styles As Object, styleName As String) As Object
        If styles Is Nothing OrElse String.IsNullOrWhiteSpace(styleName) Then Return Nothing

        Try
            Dim n As Integer = CInt(CallByName(styles, "Count", CallType.Get))
            For i As Integer = 1 To n
                Try
                    Dim it As Object = CallByName(styles, "Item", CallType.Method, i)
                    Dim nm As String = Convert.ToString(CallByName(it, "Name", CallType.Get), CultureInfo.InvariantCulture)
                    If String.Equals(NormalizeStyleName(nm), NormalizeStyleName(styleName), StringComparison.OrdinalIgnoreCase) Then
                        Return it
                    End If
                Catch
                End Try
            Next
        Catch
        End Try

        Return Nothing
    End Function

    Private Shared Function NormalizeStyleName(value As String) As String
        If String.IsNullOrWhiteSpace(value) Then Return ""
        Dim text As String = value.Trim().Replace(ChrW(&HA0), " ")
        Do While text.Contains("  ")
            text = text.Replace("  ", " ")
        Loop
        Return text
    End Function
End Class
