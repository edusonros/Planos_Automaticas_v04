Option Strict On

Namespace DimensioningCommon
    Public Enum DimensioningRejectReason
        None = 0
        NoSafeLane = 1
        ProtectedZone = 2
        OutOfSheet = 3
        CreateFail = 4
        ConnectedFail = 5
        Floating = 6
        FloatingVisible = 7
        DisplayDataMissing = 8
        ValueDelta = 9
        PostDuplicate = 10
        RefInvalid = 11
        PlacementFailed = 12
        CreationFailed = 13
        InvalidDeleted = 14
        ComException = 15
        UnsupportedGeometry = 16
        IsometricSkipped = 17
        ViewRejected = 18
        Unknown = 99
    End Enum
End Namespace
