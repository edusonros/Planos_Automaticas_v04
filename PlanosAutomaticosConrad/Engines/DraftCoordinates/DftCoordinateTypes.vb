Option Strict Off

Imports System
Imports System.Collections.Generic

Namespace DraftCoordinates
    Public Enum DftCoordinateSpace
        Unknown = 0
        ViewLocal = 1
        Sheet = 2
    End Enum

    Public Enum DftDimensionRangeClassification
        Unknown = 0
        Sheet = 1
        ViewLocal = 2
    End Enum

    Public Structure ViewPoint
        Public Sub New(x As Double, y As Double)
            Me.X = x
            Me.Y = y
        End Sub

        Public Property X As Double
        Public Property Y As Double
    End Structure

    Public Structure SheetPoint
        Public Sub New(x As Double, y As Double)
            Me.X = x
            Me.Y = y
        End Sub

        Public Property X As Double
        Public Property Y As Double
    End Structure

    Public Structure ViewRange
        Public Sub New(x1 As Double, y1 As Double, x2 As Double, y2 As Double)
            Me.MinX = Math.Min(x1, x2)
            Me.MinY = Math.Min(y1, y2)
            Me.MaxX = Math.Max(x1, x2)
            Me.MaxY = Math.Max(y1, y2)
        End Sub

        Public Property MinX As Double
        Public Property MinY As Double
        Public Property MaxX As Double
        Public Property MaxY As Double

        Public ReadOnly Property Width As Double
            Get
                Return Math.Abs(MaxX - MinX)
            End Get
        End Property

        Public ReadOnly Property Height As Double
            Get
                Return Math.Abs(MaxY - MinY)
            End Get
        End Property

        Public ReadOnly Property Center As ViewPoint
            Get
                Return New ViewPoint((MinX + MaxX) * 0.5R, (MinY + MaxY) * 0.5R)
            End Get
        End Property

        Public ReadOnly Property TopLeft As ViewPoint
            Get
                Return New ViewPoint(MinX, MaxY)
            End Get
        End Property

        Public ReadOnly Property TopRight As ViewPoint
            Get
                Return New ViewPoint(MaxX, MaxY)
            End Get
        End Property

        Public ReadOnly Property BottomRight As ViewPoint
            Get
                Return New ViewPoint(MaxX, MinY)
            End Get
        End Property

        Public ReadOnly Property BottomLeft As ViewPoint
            Get
                Return New ViewPoint(MinX, MinY)
            End Get
        End Property
    End Structure

    Public Structure SheetRange
        Public Sub New(x1 As Double, y1 As Double, x2 As Double, y2 As Double)
            Me.MinX = Math.Min(x1, x2)
            Me.MinY = Math.Min(y1, y2)
            Me.MaxX = Math.Max(x1, x2)
            Me.MaxY = Math.Max(y1, y2)
        End Sub

        Public Property MinX As Double
        Public Property MinY As Double
        Public Property MaxX As Double
        Public Property MaxY As Double

        Public ReadOnly Property Width As Double
            Get
                Return Math.Abs(MaxX - MinX)
            End Get
        End Property

        Public ReadOnly Property Height As Double
            Get
                Return Math.Abs(MaxY - MinY)
            End Get
        End Property

        Public ReadOnly Property Center As SheetPoint
            Get
                Return New SheetPoint((MinX + MaxX) * 0.5R, (MinY + MaxY) * 0.5R)
            End Get
        End Property

        Public ReadOnly Property TopLeft As SheetPoint
            Get
                Return New SheetPoint(MinX, MaxY)
            End Get
        End Property

        Public ReadOnly Property TopRight As SheetPoint
            Get
                Return New SheetPoint(MaxX, MaxY)
            End Get
        End Property

        Public ReadOnly Property BottomRight As SheetPoint
            Get
                Return New SheetPoint(MaxX, MinY)
            End Get
        End Property

        Public ReadOnly Property BottomLeft As SheetPoint
            Get
                Return New SheetPoint(MinX, MinY)
            End Get
        End Property

        Public Function ContainsPoint(point As SheetPoint) As Boolean
            Return point.X >= MinX AndAlso point.X <= MaxX AndAlso point.Y >= MinY AndAlso point.Y <= MaxY
        End Function

        Public Function ContainsRange(other As SheetRange) As Boolean
            Return other.MinX >= MinX AndAlso other.MaxX <= MaxX AndAlso other.MinY >= MinY AndAlso other.MaxY <= MaxY
        End Function

        Public Function Intersects(other As SheetRange) As Boolean
            If other.MaxX < MinX OrElse other.MinX > MaxX Then Return False
            If other.MaxY < MinY OrElse other.MinY > MaxY Then Return False
            Return True
        End Function
    End Structure

    Public Structure RawDimensionRange
        Public Sub New(x1 As Double, y1 As Double, x2 As Double, y2 As Double)
            Me.RawX1 = x1
            Me.RawY1 = y1
            Me.RawX2 = x2
            Me.RawY2 = y2
            Me.MinX = Math.Min(x1, x2)
            Me.MinY = Math.Min(y1, y2)
            Me.MaxX = Math.Max(x1, x2)
            Me.MaxY = Math.Max(y1, y2)
        End Sub

        Public Property RawX1 As Double
        Public Property RawY1 As Double
        Public Property RawX2 As Double
        Public Property RawY2 As Double
        Public Property MinX As Double
        Public Property MinY As Double
        Public Property MaxX As Double
        Public Property MaxY As Double

        Public ReadOnly Property Width As Double
            Get
                Return Math.Abs(MaxX - MinX)
            End Get
        End Property

        Public ReadOnly Property Height As Double
            Get
                Return Math.Abs(MaxY - MinY)
            End Get
        End Property

        Public ReadOnly Property CenterX As Double
            Get
                Return (MinX + MaxX) * 0.5R
            End Get
        End Property

        Public ReadOnly Property CenterY As Double
            Get
                Return (MinY + MaxY) * 0.5R
            End Get
        End Property

        Public Function AsViewRangeForDiagnosticsOnly() As ViewRange
            Return New ViewRange(MinX, MinY, MaxX, MaxY)
        End Function
    End Structure

    Public Class DftCoordinatePointDiagnostic
        Public Property SourceSpace As DftCoordinateSpace = DftCoordinateSpace.Unknown
        Public Property SourceX As Double = Double.NaN
        Public Property SourceY As Double = Double.NaN
        Public Property DestinationSpace As DftCoordinateSpace = DftCoordinateSpace.Unknown
        Public Property ResultX As Double = Double.NaN
        Public Property ResultY As Double = Double.NaN
        Public Property DrawingViewName As String = ""
        Public Property DrawingViewIndex As Integer
        Public Property ScaleFactor As Double = Double.NaN
        Public Property RotationAngle As Double = Double.NaN
        Public Property OriginX As Double = Double.NaN
        Public Property OriginY As Double = Double.NaN
        Public Property MethodUsed As String = ""
        Public Property Success As Boolean
        Public Property FailureReason As String = ""
    End Class

    Public Class DftCoordinateRangeCornerDiagnostic
        Public Property CornerName As String = ""
        Public Property SourceX As Double = Double.NaN
        Public Property SourceY As Double = Double.NaN
        Public Property ResultX As Double = Double.NaN
        Public Property ResultY As Double = Double.NaN
        Public Property Success As Boolean
        Public Property FailureReason As String = ""
    End Class

    Public Class DftCoordinateRangeDiagnostic
        Public Property SourceSpace As DftCoordinateSpace = DftCoordinateSpace.Unknown
        Public Property DestinationSpace As DftCoordinateSpace = DftCoordinateSpace.Unknown
        Public Property SourceMinX As Double = Double.NaN
        Public Property SourceMinY As Double = Double.NaN
        Public Property SourceMaxX As Double = Double.NaN
        Public Property SourceMaxY As Double = Double.NaN
        Public Property ResultMinX As Double = Double.NaN
        Public Property ResultMinY As Double = Double.NaN
        Public Property ResultMaxX As Double = Double.NaN
        Public Property ResultMaxY As Double = Double.NaN
        Public Property DrawingViewName As String = ""
        Public Property DrawingViewIndex As Integer
        Public Property ScaleFactor As Double = Double.NaN
        Public Property RotationAngle As Double = Double.NaN
        Public Property OriginX As Double = Double.NaN
        Public Property OriginY As Double = Double.NaN
        Public Property MethodUsed As String = ""
        Public Property Success As Boolean
        Public Property FailureReason As String = ""
        Public Property Corners As New List(Of DftCoordinateRangeCornerDiagnostic)()
    End Class

    Public Class DftDrawingViewSnapshot
        Public Property DrawingViewName As String = ""
        Public Property DrawingViewIndex As Integer
        Public Property ScaleFactor As Double = Double.NaN
        Public Property RotationAngle As Double = Double.NaN
        Public Property OriginAvailable As Boolean
        Public Property OriginX As Double = Double.NaN
        Public Property OriginY As Double = Double.NaN
        Public Property ViewRangeAvailable As Boolean
        Public Property ViewRange As ViewRange
        Public Property CaptureErrors As New List(Of String)()
    End Class

    Public Class DftDimensionRangeDiagnosticContext
        Public Property HasBodySheet As Boolean
        Public Property BodySheet As SheetRange
        Public Property HasTargetSheet As Boolean
        Public Property TargetSheet As SheetPoint
        Public Property KnownGeometrySheetPoints As New List(Of SheetPoint)()
    End Class

    Public Class DftDimensionRangeHypothesisEvaluation
        Public Property HypothesisName As String = ""
        Public Property AssumedSpace As DftCoordinateSpace = DftCoordinateSpace.Unknown
        Public Property Success As Boolean
        Public Property FailureReason As String = ""
        Public Property SheetRange As SheetRange
        Public Property TransformDiagnostic As DftCoordinateRangeDiagnostic
        Public Property InsideBodySheet As Boolean?
        Public Property IntersectsBodySheet As Boolean?
        Public Property ContainsTargetSheet As Boolean?
        Public Property DistanceFromBodyCenter As Double = Double.NaN
        Public Property DistanceFromTargetToRangeCenter As Double = Double.NaN
        Public Property DistanceFromNearestKnownGeometryPointToRangeCenter As Double = Double.NaN
        Public Property Evidence As New List(Of String)()
    End Class

    Public Class DftDimensionRangeClassificationResult
        Public Property Classification As DftDimensionRangeClassification = DftDimensionRangeClassification.Unknown
        Public Property ClassificationReason As String = ""
        Public Property RawRange As RawDimensionRange
        Public Property DrawingView As DftDrawingViewSnapshot
        Public Property HypothesisSheet As DftDimensionRangeHypothesisEvaluation
        Public Property HypothesisViewLocal As DftDimensionRangeHypothesisEvaluation
    End Class
End Namespace
