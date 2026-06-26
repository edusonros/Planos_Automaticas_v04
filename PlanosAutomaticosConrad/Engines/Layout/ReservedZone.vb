Imports System.Globalization

Public Class ReservedZone
    Public Property ZoneName As String
    Public Property MinX As Double
    Public Property MinY As Double
    Public Property MaxX As Double
    Public Property MaxY As Double
    Public Property Notes As String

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

    Public Function ToLogString() As String
        Return "minX=" & MinX.ToString("0.######", CultureInfo.InvariantCulture) &
               " minY=" & MinY.ToString("0.######", CultureInfo.InvariantCulture) &
               " maxX=" & MaxX.ToString("0.######", CultureInfo.InvariantCulture) &
               " maxY=" & MaxY.ToString("0.######", CultureInfo.InvariantCulture)
    End Function
End Class
