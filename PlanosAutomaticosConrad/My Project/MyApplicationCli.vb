Option Strict On

Namespace My
    Partial Friend Class MyApplication
        Protected Overrides Function OnStartup(eventArgs As Global.Microsoft.VisualBasic.ApplicationServices.StartupEventArgs) As Boolean
            Dim cliArgs = eventArgs.CommandLine.ToArray()
            If DimensioningComparisonCliRunner.TryHandleCommandLineArgs(cliArgs) Then
                Environment.Exit(Environment.ExitCode)
            End If
            If Dft00Vs01ComparatorCliRunner.TryHandleCommandLineArgs(cliArgs) Then
                Environment.Exit(Environment.ExitCode)
            End If
            If CoordRange0CliRunner.TryHandleCommandLineArgs(cliArgs) Then
                Environment.Exit(Environment.ExitCode)
            End If
            If CoordinateContractMatrixCliRunner.TryHandleCommandLineArgs(cliArgs) Then
                Environment.Exit(Environment.ExitCode)
            End If

            Return MyBase.OnStartup(eventArgs)
        End Function
    End Class
End Namespace
