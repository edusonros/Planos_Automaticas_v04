Imports System
Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq

Public Class ADBOReferencePointInfo
    Public Property PointKind As String
    Public Property SourceMethod As String
    Public Property XView As Double?
    Public Property YView As Double?
    Public Property XSheet As Double
    Public Property YSheet As Double
    Public Property Success As Boolean = True
    Public Property IsProximityPoint As Boolean
End Class

Public NotInheritable Class ADBOReferencePointKit
    Private Const DefaultProximityOffsetM As Double = 0.008R

    Private Sub New()
    End Sub

    Public Shared Function BuildForLine(line As DrawingViewLineInfo) As List(Of ADBOReferencePointInfo)
        Dim points As New List(Of ADBOReferencePointInfo)()
        If line Is Nothing Then Return points

        points.Add(New ADBOReferencePointInfo With {.PointKind = "StartPoint", .SourceMethod = "GetStartPoint", .XView = line.ViewX1, .YView = line.ViewY1, .XSheet = line.X1, .YSheet = line.Y1})
        points.Add(New ADBOReferencePointInfo With {.PointKind = "EndPoint", .SourceMethod = "GetEndPoint", .XView = line.ViewX2, .YView = line.ViewY2, .XSheet = line.X2, .YSheet = line.Y2})
        points.Add(New ADBOReferencePointInfo With {.PointKind = "MidPoint", .SourceMethod = "Calculated", .XView = (line.ViewX1 + line.ViewX2) * 0.5R, .YView = (line.ViewY1 + line.ViewY2) * 0.5R, .XSheet = line.MidX, .YSheet = line.MidY})
        points.Add(New ADBOReferencePointInfo With {.PointKind = "RangeCenter", .SourceMethod = "Calculated", .XSheet = line.MidX, .YSheet = line.MidY})

        Dim offset As Double = Math.Max(DefaultProximityOffsetM, line.Length * 0.02R)
        points.Add(New ADBOReferencePointInfo With {.PointKind = "ProximityTop", .SourceMethod = "Calculated", .XSheet = line.MidX, .YSheet = line.MidY + offset, .IsProximityPoint = True})
        points.Add(New ADBOReferencePointInfo With {.PointKind = "ProximityBottom", .SourceMethod = "Calculated", .XSheet = line.MidX, .YSheet = line.MidY - offset, .IsProximityPoint = True})
        points.Add(New ADBOReferencePointInfo With {.PointKind = "ProximityLeft", .SourceMethod = "Calculated", .XSheet = line.MidX - offset, .YSheet = line.MidY, .IsProximityPoint = True})
        points.Add(New ADBOReferencePointInfo With {.PointKind = "ProximityRight", .SourceMethod = "Calculated", .XSheet = line.MidX + offset, .YSheet = line.MidY, .IsProximityPoint = True})

        Return points
    End Function

    Public Shared Function BuildForCircle(circle As DrawingViewCircleInfo) As List(Of ADBOReferencePointInfo)
        Dim points As New List(Of ADBOReferencePointInfo)()
        If circle Is Nothing Then Return points

        points.Add(New ADBOReferencePointInfo With {.PointKind = "CenterPoint", .SourceMethod = "GetCenterPoint", .XView = circle.ViewCenterX, .YView = circle.ViewCenterY, .XSheet = circle.CenterX, .YSheet = circle.CenterY})

        Dim radius As Double = Math.Max(circle.Radius, DefaultProximityOffsetM)
        points.Add(New ADBOReferencePointInfo With {.PointKind = "LeftPoint", .SourceMethod = "Calculated", .XSheet = circle.CenterX - radius, .YSheet = circle.CenterY})
        points.Add(New ADBOReferencePointInfo With {.PointKind = "RightPoint", .SourceMethod = "Calculated", .XSheet = circle.CenterX + radius, .YSheet = circle.CenterY})
        points.Add(New ADBOReferencePointInfo With {.PointKind = "TopPoint", .SourceMethod = "Calculated", .XSheet = circle.CenterX, .YSheet = circle.CenterY + radius})
        points.Add(New ADBOReferencePointInfo With {.PointKind = "BottomPoint", .SourceMethod = "Calculated", .XSheet = circle.CenterX, .YSheet = circle.CenterY - radius})
        points.Add(New ADBOReferencePointInfo With {.PointKind = "Quadrant45", .SourceMethod = "Calculated", .XSheet = circle.CenterX + (radius / Math.Sqrt(2.0R)), .YSheet = circle.CenterY + (radius / Math.Sqrt(2.0R))})
        points.Add(New ADBOReferencePointInfo With {.PointKind = "Quadrant135", .SourceMethod = "Calculated", .XSheet = circle.CenterX - (radius / Math.Sqrt(2.0R)), .YSheet = circle.CenterY + (radius / Math.Sqrt(2.0R))})
        points.Add(New ADBOReferencePointInfo With {.PointKind = "Quadrant225", .SourceMethod = "Calculated", .XSheet = circle.CenterX - (radius / Math.Sqrt(2.0R)), .YSheet = circle.CenterY - (radius / Math.Sqrt(2.0R))})
        points.Add(New ADBOReferencePointInfo With {.PointKind = "Quadrant315", .SourceMethod = "Calculated", .XSheet = circle.CenterX + (radius / Math.Sqrt(2.0R)), .YSheet = circle.CenterY - (radius / Math.Sqrt(2.0R))})

        Return points
    End Function

    Public Shared Function BuildForArc(arc As DrawingViewArcInfo) As List(Of ADBOReferencePointInfo)
        Dim points As New List(Of ADBOReferencePointInfo)()
        If arc Is Nothing Then Return points

        points.Add(New ADBOReferencePointInfo With {.PointKind = "CenterPoint", .SourceMethod = "GetCenterPoint", .XView = arc.ViewCenterX, .YView = arc.ViewCenterY, .XSheet = arc.CenterX, .YSheet = arc.CenterY})
        If Not IsZeroPoint(arc.StartX, arc.StartY) Then
            points.Add(New ADBOReferencePointInfo With {.PointKind = "StartPoint", .SourceMethod = "GetStartPoint", .XView = arc.ViewStartX, .YView = arc.ViewStartY, .XSheet = arc.StartX, .YSheet = arc.StartY})
        End If
        If Not IsZeroPoint(arc.EndX, arc.EndY) Then
            points.Add(New ADBOReferencePointInfo With {.PointKind = "EndPoint", .SourceMethod = "GetEndPoint", .XView = arc.ViewEndX, .YView = arc.ViewEndY, .XSheet = arc.EndX, .YSheet = arc.EndY})
        End If

        If points.Any(Function(p) p.PointKind = "StartPoint") AndAlso points.Any(Function(p) p.PointKind = "EndPoint") Then
            Dim sp = points.First(Function(p) p.PointKind = "StartPoint")
            Dim ep = points.First(Function(p) p.PointKind = "EndPoint")
            points.Add(New ADBOReferencePointInfo With {.PointKind = "MidArcApprox", .SourceMethod = "Calculated", .XSheet = (sp.XSheet + ep.XSheet) * 0.5R, .YSheet = (sp.YSheet + ep.YSheet) * 0.5R})
        End If

        Dim radius As Double = Math.Max(arc.Radius, DefaultProximityOffsetM)
        points.Add(New ADBOReferencePointInfo With {.PointKind = "RangeLeft", .SourceMethod = "Calculated", .XSheet = arc.CenterX - radius, .YSheet = arc.CenterY})
        points.Add(New ADBOReferencePointInfo With {.PointKind = "RangeRight", .SourceMethod = "Calculated", .XSheet = arc.CenterX + radius, .YSheet = arc.CenterY})
        points.Add(New ADBOReferencePointInfo With {.PointKind = "RangeTop", .SourceMethod = "Calculated", .XSheet = arc.CenterX, .YSheet = arc.CenterY + radius})
        points.Add(New ADBOReferencePointInfo With {.PointKind = "RangeBottom", .SourceMethod = "Calculated", .XSheet = arc.CenterX, .YSheet = arc.CenterY - radius})

        Return points
    End Function

    Public Shared Function ChoosePointForLine(line As DrawingViewLineInfo, side As DimensionPlacementSide) As DimensionSheetPoint
        Return ToSheetPoint(ChoosePointInfoForLine(line, side), line?.MidX, line?.MidY)
    End Function

    Public Shared Function ChooseTouchPointForLine(line As DrawingViewLineInfo) As DimensionSheetPoint
        Return ToSheetPoint(ChooseTouchPointInfoForLine(line), line?.MidX, line?.MidY)
    End Function

    Public Shared Function ChoosePointInfoForLine(line As DrawingViewLineInfo, side As DimensionPlacementSide) As ADBOReferencePointInfo
        If line Is Nothing Then Return Nothing
        Dim kind As String = "MidPoint"
        Select Case side
            Case DimensionPlacementSide.Top : kind = "ProximityTop"
            Case DimensionPlacementSide.Bottom : kind = "ProximityBottom"
            Case DimensionPlacementSide.Left : kind = "ProximityLeft"
            Case DimensionPlacementSide.Right : kind = "ProximityRight"
        End Select

        Dim point As ADBOReferencePointInfo = line.ReferencePoints.FirstOrDefault(Function(p) String.Equals(p.PointKind, kind, StringComparison.OrdinalIgnoreCase) AndAlso p.Success)
        If point Is Nothing Then point = line.ReferencePoints.FirstOrDefault(Function(p) String.Equals(p.PointKind, "MidPoint", StringComparison.OrdinalIgnoreCase) AndAlso p.Success)
        If point Is Nothing Then
            Return New ADBOReferencePointInfo With {
                .PointKind = "FallbackMidPoint",
                .SourceMethod = "Fallback",
                .XSheet = line.MidX,
                .YSheet = line.MidY
            }
        End If
        Return point
    End Function

    Public Shared Function ChooseTouchPointInfoForLine(line As DrawingViewLineInfo) As ADBOReferencePointInfo
        If line Is Nothing Then Return Nothing
        Dim point As ADBOReferencePointInfo = line.ReferencePoints.FirstOrDefault(Function(p) String.Equals(p.PointKind, "MidPoint", StringComparison.OrdinalIgnoreCase) AndAlso p.Success)
        If point Is Nothing Then point = line.ReferencePoints.FirstOrDefault(Function(p) String.Equals(p.PointKind, "RangeCenter", StringComparison.OrdinalIgnoreCase) AndAlso p.Success)
        If point Is Nothing Then
            Return New ADBOReferencePointInfo With {
                .PointKind = "FallbackMidPoint",
                .SourceMethod = "Fallback",
                .XSheet = line.MidX,
                .YSheet = line.MidY
            }
        End If
        Return point
    End Function

    Public Shared Function ChoosePointForCircle(circle As DrawingViewCircleInfo, side As DimensionPlacementSide) As DimensionSheetPoint
        Return ToSheetPoint(ChoosePointInfoForCircle(circle, side), circle?.CenterX, circle?.CenterY)
    End Function

    Public Shared Function ChooseTouchPointForCircle(circle As DrawingViewCircleInfo) As DimensionSheetPoint
        Return ToSheetPoint(ChooseTouchPointInfoForCircle(circle), circle?.CenterX, circle?.CenterY)
    End Function

    Public Shared Function ChoosePointInfoForCircle(circle As DrawingViewCircleInfo, side As DimensionPlacementSide) As ADBOReferencePointInfo
        If circle Is Nothing Then Return Nothing
        Dim kind As String = "CenterPoint"
        Select Case side
            Case DimensionPlacementSide.Left : kind = "LeftPoint"
            Case DimensionPlacementSide.Right : kind = "RightPoint"
            Case DimensionPlacementSide.Top : kind = "TopPoint"
            Case DimensionPlacementSide.Bottom : kind = "BottomPoint"
        End Select

        Dim point As ADBOReferencePointInfo = circle.ReferencePoints.FirstOrDefault(Function(p) String.Equals(p.PointKind, kind, StringComparison.OrdinalIgnoreCase) AndAlso p.Success)
        If point Is Nothing Then point = circle.ReferencePoints.FirstOrDefault(Function(p) String.Equals(p.PointKind, "CenterPoint", StringComparison.OrdinalIgnoreCase) AndAlso p.Success)
        If point Is Nothing Then
            Return New ADBOReferencePointInfo With {
                .PointKind = "FallbackCenterPoint",
                .SourceMethod = "Fallback",
                .XSheet = circle.CenterX,
                .YSheet = circle.CenterY
            }
        End If
        Return point
    End Function

    Public Shared Function ChooseTouchPointInfoForCircle(circle As DrawingViewCircleInfo) As ADBOReferencePointInfo
        If circle Is Nothing Then Return Nothing
        Dim point As ADBOReferencePointInfo = circle.ReferencePoints.FirstOrDefault(Function(p) String.Equals(p.PointKind, "CenterPoint", StringComparison.OrdinalIgnoreCase) AndAlso p.Success)
        If point Is Nothing Then
            Return New ADBOReferencePointInfo With {
                .PointKind = "FallbackCenterPoint",
                .SourceMethod = "Fallback",
                .XSheet = circle.CenterX,
                .YSheet = circle.CenterY
            }
        End If
        Return point
    End Function

    Public Shared Function ChoosePointForArc(arc As DrawingViewArcInfo, side As DimensionPlacementSide) As DimensionSheetPoint
        Return ToSheetPoint(ChoosePointInfoForArc(arc, side), arc?.CenterX, arc?.CenterY)
    End Function

    Public Shared Function ChooseTouchPointForArc(arc As DrawingViewArcInfo) As DimensionSheetPoint
        Return ToSheetPoint(ChooseTouchPointInfoForArc(arc), arc?.CenterX, arc?.CenterY)
    End Function

    Public Shared Function ChoosePointInfoForArc(arc As DrawingViewArcInfo, side As DimensionPlacementSide) As ADBOReferencePointInfo
        If arc Is Nothing Then Return Nothing
        Dim kind As String = "CenterPoint"
        Select Case side
            Case DimensionPlacementSide.Left : kind = "RangeLeft"
            Case DimensionPlacementSide.Right : kind = "RangeRight"
            Case DimensionPlacementSide.Top : kind = "RangeTop"
            Case DimensionPlacementSide.Bottom : kind = "RangeBottom"
        End Select

        Dim point As ADBOReferencePointInfo = arc.ReferencePoints.FirstOrDefault(Function(p) String.Equals(p.PointKind, kind, StringComparison.OrdinalIgnoreCase) AndAlso p.Success)
        If point Is Nothing Then point = arc.ReferencePoints.FirstOrDefault(Function(p) String.Equals(p.PointKind, "MidArcApprox", StringComparison.OrdinalIgnoreCase) AndAlso p.Success)
        If point Is Nothing Then point = arc.ReferencePoints.FirstOrDefault(Function(p) String.Equals(p.PointKind, "CenterPoint", StringComparison.OrdinalIgnoreCase) AndAlso p.Success)
        If point Is Nothing Then
            Return New ADBOReferencePointInfo With {
                .PointKind = "FallbackCenterPoint",
                .SourceMethod = "Fallback",
                .XSheet = arc.CenterX,
                .YSheet = arc.CenterY
            }
        End If
        Return point
    End Function

    Public Shared Function ChooseTouchPointInfoForArc(arc As DrawingViewArcInfo) As ADBOReferencePointInfo
        If arc Is Nothing Then Return Nothing
        Dim point As ADBOReferencePointInfo = arc.ReferencePoints.FirstOrDefault(Function(p) String.Equals(p.PointKind, "MidArcApprox", StringComparison.OrdinalIgnoreCase) AndAlso p.Success)
        If point Is Nothing Then point = arc.ReferencePoints.FirstOrDefault(Function(p) String.Equals(p.PointKind, "CenterPoint", StringComparison.OrdinalIgnoreCase) AndAlso p.Success)
        If point Is Nothing Then
            Return New ADBOReferencePointInfo With {
                .PointKind = "FallbackCenterPoint",
                .SourceMethod = "Fallback",
                .XSheet = arc.CenterX,
                .YSheet = arc.CenterY
            }
        End If
        Return point
    End Function

    Public Shared Sub LogPointKit(logger As AppLogger, viewName As String, entityType As String, entityId As String, points As IEnumerable(Of ADBOReferencePointInfo))
        If logger Is Nothing Then Return
        logger.Log("[ADBO][GEOM][" & entityType & "] view=" & viewName & " entity=" & entityId)
        For Each point In If(points, Enumerable.Empty(Of ADBOReferencePointInfo)())
            logger.Log(String.Format(CultureInfo.InvariantCulture,
                                     "[ADBO][POINTKIT][{0}] view={1} entity={2} kind={3} method={4} x={5:0.######} y={6:0.######} ok={7}",
                                     entityType,
                                     viewName,
                                     entityId,
                                     point.PointKind,
                                     point.SourceMethod,
                                     point.XSheet,
                                     point.YSheet,
                                     point.Success.ToString()))
        Next
    End Sub

    Private Shared Function IsZeroPoint(x As Double, y As Double) As Boolean
        Return Math.Abs(x) <= 0.0000001R AndAlso Math.Abs(y) <= 0.0000001R
    End Function

    Private Shared Function ToSheetPoint(point As ADBOReferencePointInfo, fallbackX As Double?, fallbackY As Double?) As DimensionSheetPoint
        If point IsNot Nothing Then
            Return New DimensionSheetPoint With {
                .X = point.XSheet,
                .Y = point.YSheet
            }
        End If

        Return New DimensionSheetPoint With {
            .X = If(fallbackX.HasValue, fallbackX.Value, 0R),
            .Y = If(fallbackY.HasValue, fallbackY.Value, 0R)
        }
    End Function
End Class
