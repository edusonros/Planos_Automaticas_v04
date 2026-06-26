Option Strict Off

Public Class BoundingBox2D
    Public Property MinX As Double
    Public Property MinY As Double
    Public Property MaxX As Double
    Public Property MaxY As Double

    Public ReadOnly Property Width As Double
        Get
            Return Math.Max(0R, MaxX - MinX)
        End Get
    End Property

    Public ReadOnly Property Height As Double
        Get
            Return Math.Max(0R, MaxY - MinY)
        End Get
    End Property
End Class
