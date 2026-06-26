Imports System.Collections.Generic

Public Class DimensionResult
    Public Property Success As Boolean
    Public Property DftPath As String
    Public Property ViewsProcessed As New List(Of String)()
    Public Property FramesValid As Integer
    Public Property TotalLines As Integer
    Public Property TotalCircles As Integer
    Public Property TotalArcs As Integer
    Public Property CandidatesGenerated As Integer
    Public Property DimensionsCreated As Integer
    Public Property DimensionsValidated As Integer
    Public Property DimensionsConnected As Integer
    Public Property DimensionsFloatingVisible As Integer
    Public Property DimensionsFailed As Integer
    Public Property DimensionsDeleted As Integer
    Public Property DimensionsGhostDeleted As Integer
    Public Property DimensionsDuplicateDeleted As Integer
    Public Property DimensionsRepositioned As Integer
    Public Property Messages As New List(Of String)()
    Public Property Warnings As New List(Of String)()
    Public Property Errors As New List(Of String)()
End Class
