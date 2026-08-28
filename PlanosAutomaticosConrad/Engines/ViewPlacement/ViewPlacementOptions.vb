Public Class ViewPlacementOptions
    ' TODO: Conectar estas opciones con la logica real de Solid Edge en una fase posterior.
    Public Property ModelPath As String
    Public Property OutputFolder As String
    Public Property MainTemplateDftPath As String
    Public Property CleanTemplateDftPath As String
    Public Property PreferredSheetSize As String
    Public Property OpenSolidEdgeVisible As Boolean = True
    Public Property CreateIsometricView As Boolean
    Public Property CreateFlatPatternView As Boolean
    Public Property ContinueWithoutFlatPattern As Boolean = True
    Public Property CreateMissingFlatPattern As Boolean = False
    Public Property SaveDraft As Boolean
    Public Property KeepDraftOpen As Boolean = True
    Public Property UseStandardScales As Boolean
    Public Property MinimumVisualAreaRatio As Double = 0.1
    Public Property MainViewsScaleStepOffset As Integer = 0
    Public Property CenterSpacingStepOffset As Integer = 0
    Public Property LockPreferredTemplate As Boolean = True
    Public Property AllowOverwrite As Boolean = False
    Public Property AskBeforeOverwrite As Boolean = True
End Class
