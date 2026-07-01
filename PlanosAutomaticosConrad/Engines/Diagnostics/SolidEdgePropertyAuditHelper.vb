Option Strict Off

Imports System.Globalization
Imports System.Text

''' <summary>Auditoría de PropertySets y textos del cajetín (portado desde SolidEdgePropertyService).</summary>
Public NotInheritable Class SolidEdgePropertyAuditHelper
    Private Sub New()
    End Sub

    Public Shared Sub AppendPropertySetsAuditToStringBuilder(doc As Object, sb As StringBuilder, Optional maxPropsPerSet As Integer = 250)
        If doc Is Nothing OrElse sb Is Nothing Then Return
        Try
            sb.AppendLine("")
            sb.AppendLine("[PROPERTIES] PropertySets del documento DFT (valores actuales; el cajetín puede enlazar cualquiera de estos nombres).")
            AppendOpenDocumentPropertySets(doc, Sub(line) sb.AppendLine(line), maxPropsPerSet)
        Catch ex As Exception
            sb.AppendLine("[PROPERTIES][ERR] " & ex.Message)
        End Try
    End Sub

    Public Shared Sub AppendTitleBlockSourcesAuditToStringBuilder(dftDoc As Object, sb As StringBuilder)
        If dftDoc Is Nothing OrElse sb Is Nothing Then Return
        Try
            sb.AppendLine("")
            sb.AppendLine("[TITLEBLOCK_TEXT] Textos con fórmula / PropertyText (enlazan Custom, Summary, |R model link, etc.).")
            WalkDraftTitleBlockTextSources(dftDoc, Sub(line) sb.AppendLine(line))
        Catch ex As Exception
            sb.AppendLine("[TITLEBLOCK_TEXT][ERR] " & ex.Message)
        End Try
    End Sub

    Private Shared Sub AppendOpenDocumentPropertySets(doc As Object, emit As Action(Of String), maxPropsPerSet As Integer)
        If doc Is Nothing OrElse emit Is Nothing Then Return
        Dim fullName As String = String.Empty
        Dim docType As String = String.Empty
        Try : fullName = CStr(CallByName(doc, "FullName", CallType.Get)) : Catch : End Try
        Try : docType = TypeName(doc) : Catch : End Try
        emit("[PROPS][DOC][INSPECT] Archivo=" & fullName)
        emit("[PROPS][DOC][INSPECT] Tipo=" & docType)

        Dim sets As Object = Nothing
        Try : sets = CallByName(doc, "Properties", CallType.Get) : Catch : End Try
        If sets Is Nothing Then
            Try : sets = CallByName(doc, "PropertySets", CallType.Get) : Catch : End Try
        End If
        If sets Is Nothing Then
            emit("[PROPS][DOC][INSPECT][WARN] Documento sin colección Properties/PropertySets accesible.")
            Return
        End If

        Dim setCount As Integer = 0
        Try : setCount = CInt(CallByName(sets, "Count", CallType.Get)) : Catch : End Try
        emit("[PROPS][DOC][INSPECT] PropertySets detectados=" & setCount.ToString(CultureInfo.InvariantCulture))

        For si As Integer = 1 To setCount
            Dim setObj As Object = GetCollectionItem(sets, si)
            If setObj Is Nothing Then Continue For
            Dim setName As String = "Set#" & si.ToString(CultureInfo.InvariantCulture)
            Try : setName = CStr(CallByName(setObj, "Name", CallType.Get)) : Catch : End Try
            Dim propCount As Integer = 0
            Try : propCount = CInt(CallByName(setObj, "Count", CallType.Get)) : Catch : End Try
            emit("[PROPS][DOC][INSPECT] Set=" & setName & " Count=" & propCount.ToString(CultureInfo.InvariantCulture))

            Dim printed As Integer = 0
            For pi As Integer = 1 To propCount
                If printed >= Math.Max(1, maxPropsPerSet) Then
                    emit("[PROPS][DOC][INSPECT] Set=" & setName & " ... truncado en " & maxPropsPerSet.ToString(CultureInfo.InvariantCulture) & " propiedades.")
                    Exit For
                End If
                Dim propObj As Object = GetCollectionItem(setObj, pi)
                If propObj Is Nothing Then Continue For
                Dim propName As String = String.Empty
                Dim propValue As String = String.Empty
                Try : propName = CStr(CallByName(propObj, "Name", CallType.Get)) : Catch : End Try
                Try
                    Dim v As Object = CallByName(propObj, "Value", CallType.Get)
                    If v IsNot Nothing Then propValue = v.ToString()
                Catch
                End Try
                propValue = If(propValue, String.Empty).Replace(vbCr, " ").Replace(vbLf, " ")
                emit("[PROPS][DOC][INSPECT] " & setName & "." & propName & "='" & propValue & "'")
                printed += 1
            Next
        Next
    End Sub

    Private Shared Sub WalkDraftTitleBlockTextSources(dftDoc As Object, emit As Action(Of String))
        If dftDoc Is Nothing OrElse emit Is Nothing Then Return
        Dim sections As Object = Nothing
        Try : sections = CallByName(dftDoc, "Sections", CallType.Get) : Catch : End Try
        If sections Is Nothing Then
            emit("[TPL][SRC][WARN] No se pudo acceder a Sections del draft.")
            Return
        End If

        Dim secCount As Integer = 0
        Try : secCount = CInt(CallByName(sections, "Count", CallType.Get)) : Catch : End Try
        emit("[TPL][SRC] Secciones=" & secCount.ToString(CultureInfo.InvariantCulture))
        For si As Integer = 1 To secCount
            Dim section As Object = GetCollectionItem(sections, si)
            If section Is Nothing Then Continue For
            Dim sheets As Object = Nothing
            Try : sheets = CallByName(section, "Sheets", CallType.Get) : Catch : End Try
            If sheets Is Nothing Then Continue For
            Dim sheetCount As Integer = 0
            Try : sheetCount = CInt(CallByName(sheets, "Count", CallType.Get)) : Catch : End Try
            For shi As Integer = 1 To sheetCount
                Dim sheet As Object = GetCollectionItem(sheets, shi)
                If sheet Is Nothing Then Continue For
                InspectTitleBlockCollectionSource(sheet, "TitleBlocks", emit, si, shi)
                InspectTextCollectionSource(sheet, "Texts", emit, si, shi)
                InspectTextCollectionSource(sheet, "TextBoxes", emit, si, shi)
            Next
        Next
    End Sub

    Private Shared Sub InspectTitleBlockCollectionSource(sheet As Object,
                                                         collectionName As String,
                                                         emit As Action(Of String),
                                                         sectionIndex As Integer,
                                                         sheetIndex As Integer)
        If sheet Is Nothing OrElse emit Is Nothing Then Return
        Dim coll As Object = Nothing
        Try : coll = CallByName(sheet, collectionName, CallType.Get) : Catch : End Try
        If coll Is Nothing Then Return
        Dim count As Integer = 0
        Try : count = CInt(CallByName(coll, "Count", CallType.Get)) : Catch : End Try
        For i As Integer = 1 To count
            Dim tb As Object = GetCollectionItem(coll, i)
            If tb Is Nothing Then Continue For
            Dim tbType As String = TypeName(tb)
            emit(String.Format(CultureInfo.InvariantCulture,
                "[TPL][SRC] Section={0} Sheet={1} {2}#{3} Type={4}",
                sectionIndex, sheetIndex, collectionName, i, tbType))
            Dim textBoxes As Object = Nothing
            Try : textBoxes = CallByName(tb, "TextBoxes", CallType.Get) : Catch : End Try
            If textBoxes Is Nothing Then Continue For
            Dim txCount As Integer = 0
            Try : txCount = CInt(CallByName(textBoxes, "Count", CallType.Get)) : Catch : End Try
            For txi As Integer = 1 To txCount
                Dim tx As Object = GetCollectionItem(textBoxes, txi)
                If tx Is Nothing Then Continue For
                LogTextObjectSource(tx, emit, String.Format(CultureInfo.InvariantCulture,
                    "Section={0} Sheet={1} {2}#{3}.TextBox#{4}",
                    sectionIndex, sheetIndex, collectionName, i, txi))
            Next
        Next
    End Sub

    Private Shared Sub InspectTextCollectionSource(sheet As Object,
                                                   collectionName As String,
                                                   emit As Action(Of String),
                                                   sectionIndex As Integer,
                                                   sheetIndex As Integer)
        If sheet Is Nothing OrElse emit Is Nothing Then Return
        Dim coll As Object = Nothing
        Try : coll = CallByName(sheet, collectionName, CallType.Get) : Catch : End Try
        If coll Is Nothing Then Return
        Dim count As Integer = 0
        Try : count = CInt(CallByName(coll, "Count", CallType.Get)) : Catch : End Try
        For i As Integer = 1 To count
            Dim tx As Object = GetCollectionItem(coll, i)
            If tx Is Nothing Then Continue For
            LogTextObjectSource(tx, emit, String.Format(CultureInfo.InvariantCulture,
                "Section={0} Sheet={1} {2}#{3}",
                sectionIndex, sheetIndex, collectionName, i))
        Next
    End Sub

    Private Shared Sub LogTextObjectSource(obj As Object, emit As Action(Of String), location As String)
        If obj Is Nothing OrElse emit Is Nothing Then Return
        Dim objType As String = TypeName(obj)
        Dim objName As String = GetStringMember(obj, "Name")
        Dim txt As String = GetStringMember(obj, "Text")
        Dim value As String = GetStringMember(obj, "Value")
        Dim formula As String = GetStringMember(obj, "Formula")
        Dim visible As String = FirstNonEmpty(value, txt)
        Dim token As String = FirstNonEmpty(formula, value, txt)
        Dim srcType As String = "Texto fijo"
        Dim srcGuess As String = "No detectable"
        If Not String.IsNullOrWhiteSpace(token) Then
            Dim up As String = token.ToUpperInvariant()
            If up.Contains("|R") Then
                srcType = "PropertyText"
                srcGuess = "ModelLink (R#)"
            ElseIf up.Contains("CUSTOM") Then
                srcType = "PropertyText"
                srcGuess = "Custom"
            ElseIf up.Contains("SUMMARYINFORMATION") Then
                srcType = "PropertyText"
                srcGuess = "SummaryInformation"
            ElseIf up.Contains("PROJECTINFORMATION") Then
                srcType = "PropertyText"
                srcGuess = "ProjectInformation"
            ElseIf up.Contains("DOCUMENTSUMMARYINFORMATION") Then
                srcType = "PropertyText"
                srcGuess = "DocumentSummaryInformation"
            ElseIf up.Contains("MECHANICALMODELING") Then
                srcType = "PropertyText"
                srcGuess = "MechanicalModeling"
            ElseIf up.Contains("ACTIVE DOCUMENT") OrElse up.Contains("%{") Then
                srcType = "PropertyText"
                srcGuess = "Active Document"
            End If
        End If
        emit("[TPL][SRC] " & location & " Type=" & objType & " Name='" & objName & "' Visible='" & visible &
             "' Formula='" & formula & "' SourceType=" & srcType & " SourceGuess=" & srcGuess)
    End Sub

    Private Shared Function GetCollectionItem(collection As Object, key As Object) As Object
        If collection Is Nothing Then Return Nothing
        Try
            Return CallByName(collection, "Item", CallType.Get, key)
        Catch
            Try
                Return CallByName(collection, "Item", CallType.Method, key)
            Catch
                Return Nothing
            End Try
        End Try
    End Function

    Private Shared Function GetStringMember(obj As Object, memberName As String) As String
        If obj Is Nothing Then Return String.Empty
        Try
            Dim v As Object = CallByName(obj, memberName, CallType.Get)
            If v Is Nothing Then Return String.Empty
            Return v.ToString().Trim()
        Catch
            Return String.Empty
        End Try
    End Function

    Private Shared Function FirstNonEmpty(ParamArray values() As String) As String
        If values Is Nothing Then Return String.Empty
        For Each value In values
            If Not String.IsNullOrWhiteSpace(value) Then Return value.Trim()
        Next
        Return String.Empty
    End Function
End Class
