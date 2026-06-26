Option Strict On

Namespace EspiraConrad_Automatizacion
    <Global.Microsoft.VisualBasic.CompilerServices.DesignerGenerated()>
    Partial Public Class MainForm
        Inherits System.Windows.Forms.Form

        Private components As System.ComponentModel.IContainer

        <System.Diagnostics.DebuggerNonUserCode()>
        Protected Overrides Sub Dispose(disposing As Boolean)
            Try
                If disposing AndAlso components IsNot Nothing Then
                    components.Dispose()
                End If
            Finally
                MyBase.Dispose(disposing)
            End Try
        End Sub

        <System.Diagnostics.DebuggerStepThrough()>
        Private Sub InitializeComponent()
            Me.lblPedido = New System.Windows.Forms.Label()
            Me.txtPedido = New System.Windows.Forms.TextBox()
            Me.lblDiametroExterior = New System.Windows.Forms.Label()
            Me.txtDiametroExterior = New System.Windows.Forms.TextBox()
            Me.lblDiametroInterior = New System.Windows.Forms.Label()
            Me.txtDiametroInterior = New System.Windows.Forms.TextBox()
            Me.lblPaso = New System.Windows.Forms.Label()
            Me.txtPaso = New System.Windows.Forms.TextBox()
            Me.lblEspesor = New System.Windows.Forms.Label()
            Me.txtEspesor = New System.Windows.Forms.TextBox()
            Me.lblOutputFolder = New System.Windows.Forms.Label()
            Me.txtOutputFolder = New System.Windows.Forms.TextBox()
            Me.btnSeleccionarCarpeta = New System.Windows.Forms.Button()
            Me.btnCargarDatosPrueba = New System.Windows.Forms.Button()
            Me.btnProbarSolidEdge = New System.Windows.Forms.Button()
            Me.btnGenerar = New System.Windows.Forms.Button()
            Me.chkUsarMedidasManualesCorte = New System.Windows.Forms.CheckBox()
            Me.lblManualDiametroInterior = New System.Windows.Forms.Label()
            Me.txtManualDiametroInterior = New System.Windows.Forms.TextBox()
            Me.lblManualAnguloApertura = New System.Windows.Forms.Label()
            Me.txtManualAnguloApertura = New System.Windows.Forms.TextBox()
            Me.lblLog = New System.Windows.Forms.Label()
            Me.rtbLog = New System.Windows.Forms.RichTextBox()
            Me.lblProgressStatus = New System.Windows.Forms.Label()
            Me.progressGeneracion = New System.Windows.Forms.ProgressBar()
            Me.chkMostrarSolidEdgeMini = New System.Windows.Forms.CheckBox()
            Me.SuspendLayout()
            '
            'lblPedido
            '
            Me.lblPedido.AutoSize = True
            Me.lblPedido.Location = New System.Drawing.Point(24, 24)
            Me.lblPedido.Name = "lblPedido"
            Me.lblPedido.Size = New System.Drawing.Size(40, 13)
            Me.lblPedido.TabIndex = 0
            Me.lblPedido.Text = "Pedido"
            '
            'txtPedido
            '
            Me.txtPedido.Location = New System.Drawing.Point(180, 21)
            Me.txtPedido.Name = "txtPedido"
            Me.txtPedido.Size = New System.Drawing.Size(260, 20)
            Me.txtPedido.TabIndex = 1
            '
            'lblDiametroExterior
            '
            Me.lblDiametroExterior.AutoSize = True
            Me.lblDiametroExterior.Location = New System.Drawing.Point(24, 62)
            Me.lblDiametroExterior.Name = "lblDiametroExterior"
            Me.lblDiametroExterior.Size = New System.Drawing.Size(116, 13)
            Me.lblDiametroExterior.TabIndex = 2
            Me.lblDiametroExterior.Text = "Diametro exterior (mm)"
            '
            'txtDiametroExterior
            '
            Me.txtDiametroExterior.Location = New System.Drawing.Point(180, 59)
            Me.txtDiametroExterior.Name = "txtDiametroExterior"
            Me.txtDiametroExterior.Size = New System.Drawing.Size(120, 20)
            Me.txtDiametroExterior.TabIndex = 3
            '
            'lblDiametroInterior
            '
            Me.lblDiametroInterior.AutoSize = True
            Me.lblDiametroInterior.Location = New System.Drawing.Point(24, 96)
            Me.lblDiametroInterior.Name = "lblDiametroInterior"
            Me.lblDiametroInterior.Size = New System.Drawing.Size(110, 13)
            Me.lblDiametroInterior.TabIndex = 4
            Me.lblDiametroInterior.Text = "Diametro interior (mm)"
            '
            'txtDiametroInterior
            '
            Me.txtDiametroInterior.Location = New System.Drawing.Point(180, 93)
            Me.txtDiametroInterior.Name = "txtDiametroInterior"
            Me.txtDiametroInterior.Size = New System.Drawing.Size(120, 20)
            Me.txtDiametroInterior.TabIndex = 5
            '
            'lblPaso
            '
            Me.lblPaso.AutoSize = True
            Me.lblPaso.Location = New System.Drawing.Point(24, 130)
            Me.lblPaso.Name = "lblPaso"
            Me.lblPaso.Size = New System.Drawing.Size(62, 13)
            Me.lblPaso.TabIndex = 6
            Me.lblPaso.Text = "Paso (mm)"
            '
            'txtPaso
            '
            Me.txtPaso.Location = New System.Drawing.Point(180, 127)
            Me.txtPaso.Name = "txtPaso"
            Me.txtPaso.Size = New System.Drawing.Size(120, 20)
            Me.txtPaso.TabIndex = 7
            '
            'lblEspesor
            '
            Me.lblEspesor.AutoSize = True
            Me.lblEspesor.Location = New System.Drawing.Point(24, 164)
            Me.lblEspesor.Name = "lblEspesor"
            Me.lblEspesor.Size = New System.Drawing.Size(104, 13)
            Me.lblEspesor.TabIndex = 8
            Me.lblEspesor.Text = "Espesor chapa (mm)"
            '
            'txtEspesor
            '
            Me.txtEspesor.Location = New System.Drawing.Point(180, 161)
            Me.txtEspesor.Name = "txtEspesor"
            Me.txtEspesor.Size = New System.Drawing.Size(120, 20)
            Me.txtEspesor.TabIndex = 9
            '
            'lblOutputFolder
            '
            Me.lblOutputFolder.AutoSize = True
            Me.lblOutputFolder.Location = New System.Drawing.Point(24, 204)
            Me.lblOutputFolder.Name = "lblOutputFolder"
            Me.lblOutputFolder.Size = New System.Drawing.Size(88, 13)
            Me.lblOutputFolder.TabIndex = 10
            Me.lblOutputFolder.Text = "Carpeta de salida"
            '
            'txtOutputFolder
            '
            Me.txtOutputFolder.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
                        Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
            Me.txtOutputFolder.Location = New System.Drawing.Point(180, 201)
            Me.txtOutputFolder.Name = "txtOutputFolder"
            Me.txtOutputFolder.Size = New System.Drawing.Size(393, 20)
            Me.txtOutputFolder.TabIndex = 11
            '
            'btnSeleccionarCarpeta
            '
            Me.btnSeleccionarCarpeta.Anchor = CType((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
            Me.btnSeleccionarCarpeta.Location = New System.Drawing.Point(579, 199)
            Me.btnSeleccionarCarpeta.Name = "btnSeleccionarCarpeta"
            Me.btnSeleccionarCarpeta.Size = New System.Drawing.Size(34, 24)
            Me.btnSeleccionarCarpeta.TabIndex = 12
            Me.btnSeleccionarCarpeta.Text = "..."
            Me.btnSeleccionarCarpeta.UseVisualStyleBackColor = True
            '
            'btnCargarDatosPrueba
            '
            Me.btnCargarDatosPrueba.Anchor = CType((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
            Me.btnCargarDatosPrueba.Location = New System.Drawing.Point(446, 326)
            Me.btnCargarDatosPrueba.Name = "btnCargarDatosPrueba"
            Me.btnCargarDatosPrueba.Size = New System.Drawing.Size(167, 36)
            Me.btnCargarDatosPrueba.TabIndex = 22
            Me.btnCargarDatosPrueba.Text = "CARGAR DATOS DE PRUEBA"
            Me.btnCargarDatosPrueba.UseVisualStyleBackColor = True
            Me.btnCargarDatosPrueba.Visible = False
            '
            'btnProbarSolidEdge
            '
            Me.btnProbarSolidEdge.Location = New System.Drawing.Point(180, 326)
            Me.btnProbarSolidEdge.Name = "btnProbarSolidEdge"
            Me.btnProbarSolidEdge.Size = New System.Drawing.Size(260, 36)
            Me.btnProbarSolidEdge.TabIndex = 20
            Me.btnProbarSolidEdge.Text = "PROBAR SOLID EDGE"
            Me.btnProbarSolidEdge.UseVisualStyleBackColor = True
            Me.btnProbarSolidEdge.Visible = False
            '
            'btnGenerar
            '
            Me.btnGenerar.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
                        Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
            Me.btnGenerar.Location = New System.Drawing.Point(180, 350)
            Me.btnGenerar.Name = "btnGenerar"
            Me.btnGenerar.Size = New System.Drawing.Size(433, 40)
            Me.btnGenerar.TabIndex = 21
            Me.btnGenerar.Text = "GENERAR PAR + DFT + PDF + DXF"
            Me.btnGenerar.UseVisualStyleBackColor = True
            '
            'chkUsarMedidasManualesCorte
            '
            Me.chkUsarMedidasManualesCorte.AutoSize = True
            Me.chkUsarMedidasManualesCorte.Location = New System.Drawing.Point(180, 242)
            Me.chkUsarMedidasManualesCorte.Name = "chkUsarMedidasManualesCorte"
            Me.chkUsarMedidasManualesCorte.Size = New System.Drawing.Size(225, 17)
            Me.chkUsarMedidasManualesCorte.TabIndex = 13
            Me.chkUsarMedidasManualesCorte.Text = "Introducir medicion manual de corte"
            Me.chkUsarMedidasManualesCorte.UseVisualStyleBackColor = True
            '
            'lblManualDiametroInterior
            '
            Me.lblManualDiametroInterior.AutoSize = True
            Me.lblManualDiametroInterior.Enabled = False
            Me.lblManualDiametroInterior.Location = New System.Drawing.Point(24, 276)
            Me.lblManualDiametroInterior.Name = "lblManualDiametroInterior"
            Me.lblManualDiametroInterior.Size = New System.Drawing.Size(144, 13)
            Me.lblManualDiametroInterior.TabIndex = 14
            Me.lblManualDiametroInterior.Text = "Diametro medido corte (mm)"
            '
            'txtManualDiametroInterior
            '
            Me.txtManualDiametroInterior.Enabled = False
            Me.txtManualDiametroInterior.Location = New System.Drawing.Point(180, 273)
            Me.txtManualDiametroInterior.Name = "txtManualDiametroInterior"
            Me.txtManualDiametroInterior.Size = New System.Drawing.Size(120, 20)
            Me.txtManualDiametroInterior.TabIndex = 15
            '
            'lblManualAnguloApertura
            '
            Me.lblManualAnguloApertura.AutoSize = True
            Me.lblManualAnguloApertura.Enabled = False
            Me.lblManualAnguloApertura.Location = New System.Drawing.Point(24, 310)
            Me.lblManualAnguloApertura.Name = "lblManualAnguloApertura"
            Me.lblManualAnguloApertura.Size = New System.Drawing.Size(151, 13)
            Me.lblManualAnguloApertura.TabIndex = 16
            Me.lblManualAnguloApertura.Text = "Abertura total medida (grados)"
            '
            'txtManualAnguloApertura
            '
            Me.txtManualAnguloApertura.Enabled = False
            Me.txtManualAnguloApertura.Location = New System.Drawing.Point(180, 307)
            Me.txtManualAnguloApertura.Name = "txtManualAnguloApertura"
            Me.txtManualAnguloApertura.Size = New System.Drawing.Size(120, 20)
            Me.txtManualAnguloApertura.TabIndex = 17
            '
            'lblLog
            '
            Me.lblLog.AutoSize = True
            Me.lblLog.Location = New System.Drawing.Point(24, 464)
            Me.lblLog.Name = "lblLog"
            Me.lblLog.Size = New System.Drawing.Size(25, 13)
            Me.lblLog.TabIndex = 18
            Me.lblLog.Text = "Registro"
            '
            'rtbLog
            '
            Me.rtbLog.Anchor = CType((((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Bottom) _
                        Or System.Windows.Forms.AnchorStyles.Left) _
                        Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
            Me.rtbLog.Location = New System.Drawing.Point(27, 486)
            Me.rtbLog.Name = "rtbLog"
            Me.rtbLog.ReadOnly = True
            Me.rtbLog.Size = New System.Drawing.Size(586, 126)
            Me.rtbLog.TabIndex = 19
            Me.rtbLog.Text = ""
            '
            'lblProgressStatus
            '
            Me.lblProgressStatus.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
                        Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
            Me.lblProgressStatus.Location = New System.Drawing.Point(180, 404)
            Me.lblProgressStatus.Name = "lblProgressStatus"
            Me.lblProgressStatus.Size = New System.Drawing.Size(433, 18)
            Me.lblProgressStatus.TabIndex = 23
            Me.lblProgressStatus.Text = "Preparado"
            Me.lblProgressStatus.TextAlign = System.Drawing.ContentAlignment.MiddleLeft
            '
            'progressGeneracion
            '
            Me.progressGeneracion.Anchor = CType(((System.Windows.Forms.AnchorStyles.Top Or System.Windows.Forms.AnchorStyles.Left) _
                        Or System.Windows.Forms.AnchorStyles.Right), System.Windows.Forms.AnchorStyles)
            Me.progressGeneracion.Location = New System.Drawing.Point(180, 426)
            Me.progressGeneracion.Name = "progressGeneracion"
            Me.progressGeneracion.Size = New System.Drawing.Size(433, 22)
            Me.progressGeneracion.TabIndex = 24
            '
            'chkMostrarSolidEdgeMini
            '
            Me.chkMostrarSolidEdgeMini.AutoSize = True
            Me.chkMostrarSolidEdgeMini.Checked = True
            Me.chkMostrarSolidEdgeMini.CheckState = System.Windows.Forms.CheckState.Checked
            Me.chkMostrarSolidEdgeMini.Location = New System.Drawing.Point(180, 333)
            Me.chkMostrarSolidEdgeMini.Name = "chkMostrarSolidEdgeMini"
            Me.chkMostrarSolidEdgeMini.Size = New System.Drawing.Size(263, 17)
            Me.chkMostrarSolidEdgeMini.TabIndex = 20
            Me.chkMostrarSolidEdgeMini.Text = "Mostrar Solid Edge en ventana pequeña durante el proceso"
            Me.chkMostrarSolidEdgeMini.UseVisualStyleBackColor = True
            '
            'MainForm
            '
            Me.AcceptButton = Me.btnGenerar
            Me.AutoScaleDimensions = New System.Drawing.SizeF(6.0!, 13.0!)
            Me.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font
            Me.ClientSize = New System.Drawing.Size(640, 636)
            Me.Controls.Add(Me.chkMostrarSolidEdgeMini)
            Me.Controls.Add(Me.progressGeneracion)
            Me.Controls.Add(Me.lblProgressStatus)
            Me.Controls.Add(Me.rtbLog)
            Me.Controls.Add(Me.lblLog)
            Me.Controls.Add(Me.txtManualAnguloApertura)
            Me.Controls.Add(Me.lblManualAnguloApertura)
            Me.Controls.Add(Me.txtManualDiametroInterior)
            Me.Controls.Add(Me.lblManualDiametroInterior)
            Me.Controls.Add(Me.chkUsarMedidasManualesCorte)
            Me.Controls.Add(Me.btnGenerar)
            Me.Controls.Add(Me.btnProbarSolidEdge)
            Me.Controls.Add(Me.btnCargarDatosPrueba)
            Me.Controls.Add(Me.btnSeleccionarCarpeta)
            Me.Controls.Add(Me.txtOutputFolder)
            Me.Controls.Add(Me.lblOutputFolder)
            Me.Controls.Add(Me.txtEspesor)
            Me.Controls.Add(Me.lblEspesor)
            Me.Controls.Add(Me.txtPaso)
            Me.Controls.Add(Me.lblPaso)
            Me.Controls.Add(Me.txtDiametroInterior)
            Me.Controls.Add(Me.lblDiametroInterior)
            Me.Controls.Add(Me.txtDiametroExterior)
            Me.Controls.Add(Me.lblDiametroExterior)
            Me.Controls.Add(Me.txtPedido)
            Me.Controls.Add(Me.lblPedido)
            Me.MinimumSize = New System.Drawing.Size(656, 674)
            Me.Name = "MainForm"
            Me.StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen
            Me.Text = "Espira CONRAD"
            Me.ResumeLayout(False)
            Me.PerformLayout()
        End Sub

        Friend WithEvents lblPedido As System.Windows.Forms.Label
        Friend WithEvents txtPedido As System.Windows.Forms.TextBox
        Friend WithEvents lblDiametroExterior As System.Windows.Forms.Label
        Friend WithEvents txtDiametroExterior As System.Windows.Forms.TextBox
        Friend WithEvents lblDiametroInterior As System.Windows.Forms.Label
        Friend WithEvents txtDiametroInterior As System.Windows.Forms.TextBox
        Friend WithEvents lblPaso As System.Windows.Forms.Label
        Friend WithEvents txtPaso As System.Windows.Forms.TextBox
        Friend WithEvents lblEspesor As System.Windows.Forms.Label
        Friend WithEvents txtEspesor As System.Windows.Forms.TextBox
        Friend WithEvents lblOutputFolder As System.Windows.Forms.Label
        Friend WithEvents txtOutputFolder As System.Windows.Forms.TextBox
        Friend WithEvents btnSeleccionarCarpeta As System.Windows.Forms.Button
        Friend WithEvents btnCargarDatosPrueba As System.Windows.Forms.Button
        Friend WithEvents btnProbarSolidEdge As System.Windows.Forms.Button
        Friend WithEvents btnGenerar As System.Windows.Forms.Button
        Friend WithEvents chkUsarMedidasManualesCorte As System.Windows.Forms.CheckBox
        Friend WithEvents lblManualDiametroInterior As System.Windows.Forms.Label
        Friend WithEvents txtManualDiametroInterior As System.Windows.Forms.TextBox
        Friend WithEvents lblManualAnguloApertura As System.Windows.Forms.Label
        Friend WithEvents txtManualAnguloApertura As System.Windows.Forms.TextBox
        Friend WithEvents lblLog As System.Windows.Forms.Label
        Friend WithEvents rtbLog As System.Windows.Forms.RichTextBox
        Friend WithEvents lblProgressStatus As System.Windows.Forms.Label
        Friend WithEvents progressGeneracion As System.Windows.Forms.ProgressBar
        Friend WithEvents chkMostrarSolidEdgeMini As System.Windows.Forms.CheckBox
    End Class
End Namespace
