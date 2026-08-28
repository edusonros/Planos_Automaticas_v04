Option Strict Off

Imports PlanosAutomaticosConrad.DraftCoordinates

''' <summary>
''' Tipos diagnósticos de FASE A3. DrawingViewNativeRange no es ViewRange:
''' su contrato de coordenadas sigue sin formalizarse.
''' </summary>
Public Structure DrawingViewNativeRange
    Public Sub New(x1 As Double, y1 As Double, x2 As Double, y2 As Double)
        Me.MinX = Math.Min(x1, x2)
        Me.MinY = Math.Min(y1, y2)
        Me.MaxX = Math.Max(x1, x2)
        Me.MaxY = Math.Max(y1, y2)
        Me.Available = True
    End Sub

    Public Property Available As Boolean
    Public Property MinX As Double
    Public Property MinY As Double
    Public Property MaxX As Double
    Public Property MaxY As Double
    Public Property ReadFailure As String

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

    ''' <summary>
    ''' Solo para la comparación histórica DIAGNOSTIC_HYPOTHESIS_ONLY.
    ''' No implica que DrawingView.Range sea ViewLocal.
    ''' </summary>
    Public Function AsViewRangeForDiagnosticHypothesisOnly() As ViewRange
        Return New ViewRange(MinX, MinY, MaxX, MaxY)
    End Function
End Structure

Public NotInheritable Class CoordinateContractCaseRow
    Public Property CaseId As String = ""
    Public Property CaseStatus As String = ""
    Public Property DimensionKind As String = ""
    Public Property SkipReason As String = ""

    Public Property CreationApi As String = ""
    Public Property CreationMethod As String = ""
    Public Property CreationOk As Boolean
    Public Property CreationFailure As String = ""

    Public Property ViewName As String = ""
    Public Property ViewIndex As Integer
    Public Property ScaleFactor As Double = Double.NaN
    Public Property OriginX As Double = Double.NaN
    Public Property OriginY As Double = Double.NaN

    Public Property Object1Type As String = ""
    Public Property Object2Type As String = ""

    Public Property Input1RawX As Double = Double.NaN
    Public Property Input1RawY As Double = Double.NaN
    Public Property Input1SheetX As Double = Double.NaN
    Public Property Input1SheetY As Double = Double.NaN
    Public Property Input2RawX As Double = Double.NaN
    Public Property Input2RawY As Double = Double.NaN
    Public Property Input2SheetX As Double = Double.NaN
    Public Property Input2SheetY As Double = Double.NaN

    Public Property RangeReadMethod As String = ""
    Public Property RangeReadFailure As String = ""

    Public Property RawMinX As Double = Double.NaN
    Public Property RawMinY As Double = Double.NaN
    Public Property RawMaxX As Double = Double.NaN
    Public Property RawMaxY As Double = Double.NaN
    Public Property RawWidth As Double = Double.NaN
    Public Property RawHeight As Double = Double.NaN
    Public Property RawCenterX As Double = Double.NaN
    Public Property RawCenterY As Double = Double.NaN

    Public Property A_MinX As Double = Double.NaN
    Public Property A_MinY As Double = Double.NaN
    Public Property A_MaxX As Double = Double.NaN
    Public Property A_MaxY As Double = Double.NaN
    Public Property A_Width As Double = Double.NaN
    Public Property A_Height As Double = Double.NaN
    Public Property A_CenterX As Double = Double.NaN
    Public Property A_CenterY As Double = Double.NaN
    Public Property A_WithinReasonableArea As Boolean
    Public Property A_DistanceToCertifiedGeometry As Double = Double.NaN
    Public Property A_DistanceToTarget As Double = Double.NaN
    Public Property A_Ok As Boolean

    Public Property B_MinX As Double = Double.NaN
    Public Property B_MinY As Double = Double.NaN
    Public Property B_MaxX As Double = Double.NaN
    Public Property B_MaxY As Double = Double.NaN
    Public Property B_Width As Double = Double.NaN
    Public Property B_Height As Double = Double.NaN
    Public Property B_CenterX As Double = Double.NaN
    Public Property B_CenterY As Double = Double.NaN
    Public Property B_WithinReasonableArea As Boolean
    Public Property B_DistanceToCertifiedGeometry As Double = Double.NaN
    Public Property B_DistanceToTarget As Double = Double.NaN
    Public Property B_Ok As Boolean

    Public Property RawP1X As Double = Double.NaN
    Public Property RawP1Y As Double = Double.NaN
    Public Property RawP2X As Double = Double.NaN
    Public Property RawP2Y As Double = Double.NaN
    Public Property RawP3X As Double = Double.NaN
    Public Property RawP3Y As Double = Double.NaN
    Public Property RawP4X As Double = Double.NaN
    Public Property RawP4Y As Double = Double.NaN
    Public Property SheetP1X As Double = Double.NaN
    Public Property SheetP1Y As Double = Double.NaN
    Public Property SheetP2X As Double = Double.NaN
    Public Property SheetP2Y As Double = Double.NaN
    Public Property SheetP3X As Double = Double.NaN
    Public Property SheetP3Y As Double = Double.NaN
    Public Property SheetP4X As Double = Double.NaN
    Public Property SheetP4Y As Double = Double.NaN

    Public Property HypothesisWinner As String = ""
    Public Property Reason As String = ""

    Public Property NativeMinX As Double = Double.NaN
    Public Property NativeMinY As Double = Double.NaN
    Public Property NativeMaxX As Double = Double.NaN
    Public Property NativeMaxY As Double = Double.NaN
    Public Property NativeWidth As Double = Double.NaN
    Public Property NativeHeight As Double = Double.NaN
    Public Property CertifiedMinX As Double = Double.NaN
    Public Property CertifiedMinY As Double = Double.NaN
    Public Property CertifiedMaxX As Double = Double.NaN
    Public Property CertifiedMaxY As Double = Double.NaN
    Public Property CertifiedWidth As Double = Double.NaN
    Public Property CertifiedHeight As Double = Double.NaN
    Public Property DeltaNativeMinXVsCertified As Double = Double.NaN
    Public Property DeltaNativeMinYVsCertified As Double = Double.NaN
    Public Property DeltaNativeMaxXVsCertified As Double = Double.NaN
    Public Property DeltaNativeMaxYVsCertified As Double = Double.NaN

    Public Property RoundTripViewErrorX As Double = Double.NaN
    Public Property RoundTripViewErrorY As Double = Double.NaN
    Public Property RoundTripSheetErrorX As Double = Double.NaN
    Public Property RoundTripSheetErrorY As Double = Double.NaN

    Public Property HasCertifiedTarget As Boolean
    Public Property TargetSheetX As Double = Double.NaN
    Public Property TargetSheetY As Double = Double.NaN
    Friend Property RangeReadOkInternal As Boolean
End Class
