Imports System.IO
Imports DoughTrack.Data
Imports DoughTrack.Helpers
Imports DoughTrack.Models

''' <summary>
''' Point of sale. The menu is on the left and the unsaved order is on the right.
''' </summary>
Public Class SalesView
    Inherits UserControl

    Private _search As TextBox
    Private _category As ComboBox
    Private _menuHost As FlowLayoutPanel
    Private _menuMessage As Label
    Private _orderGrid As DataGridView
    Private _orderMessage As Label
    Private _totalLabel As Label
    Private _completeButton As Button
    Private _decreaseButton As Button
    Private _increaseButton As Button
    Private _removeButton As Button
    Private ReadOnly _order As New List(Of SaleDraftLine)
    Private ReadOnly _thumbs As New List(Of Image)
    Private ReadOnly _blank As Image
    Private _offers As New Dictionary(Of Integer, MenuOffer)
    Private _loadingFilters As Boolean
    Private _saving As Boolean
    Private _taxRate As Decimal
    Private _taxLoaded As Boolean
    Private ReadOnly _totalFontPlain As New Font("Segoe UI", 16.0!, FontStyle.Bold)
    Private ReadOnly _totalFontTax As New Font("Segoe UI", 12.0!, FontStyle.Bold)

    Public Sub New()
        Dock = DockStyle.Fill
        BackColor = UiTheme.Content
        Padding = New Padding(12)
        _blank = CreateBlank()

        Dim split As New SplitContainer With {
        .Dock = DockStyle.Fill,
        .SplitterWidth = 8,
        .BackColor = UiTheme.Content,
        .Panel1MinSize = 0,
        .Panel2MinSize = 0
    }

        split.Panel1.Controls.Add(BuildMenuPanel())
        split.Panel2.Controls.Add(BuildOrderPanel())
        Controls.Add(split)

        ' Adjust the panel proportions safely.
        Dim adjustSplitter As Action = Sub()
                                           If split.IsDisposed OrElse split.Width <= split.SplitterWidth Then
                                               Return
                                           End If

                                           Dim maximumDistance As Integer =
            split.Width - split.SplitterWidth

                                           Dim desiredDistance As Integer =
            CInt(maximumDistance * 0.58)

                                           Dim safeDistance As Integer =
            Math.Max(0, Math.Min(desiredDistance, maximumDistance))

                                           If split.SplitterDistance <> safeDistance Then
                                               split.SplitterDistance = safeDistance
                                           End If
                                       End Sub

        AddHandler split.SizeChanged, Sub()
                                          adjustSplitter()
                                      End Sub

        AddHandler split.HandleCreated, Sub()
                                            adjustSplitter()
                                        End Sub

        AddHandler Disposed, Sub()
                                 ClearThumbs()
                             End Sub

        UiTheme.StyleInputs(Me)
        LoadCategories()
        ReloadMenu()
        BindOrder()
    End Sub

    Private Function BuildMenuPanel() As Control
        Dim card As New Panel With {
            .Dock = DockStyle.Fill,
            .BackColor = UiTheme.Card,
            .Padding = New Padding(12)
        }
        Dim tools As New FlowLayoutPanel With {
            .Dock = DockStyle.Top,
            .Height = 44,
            .WrapContents = False,
            .FlowDirection = FlowDirection.LeftToRight
        }
        _search = New TextBox With {.Width = 260}
        _category = New ComboBox With {.Width = 170, .DropDownStyle = ComboBoxStyle.DropDownList}
        Dim searchButton As Button = UiTheme.MakeButton("Search")
        tools.Controls.Add(_search)
        tools.Controls.Add(_category)
        tools.Controls.Add(searchButton)
        UiTheme.SetCue(_search, "Search menu items...")

        _menuMessage = New Label With {
            .Dock = DockStyle.Bottom,
            .Height = 24,
            .ForeColor = UiTheme.TextMuted,
            .TextAlign = ContentAlignment.MiddleLeft
        }
        Dim scroller As New Panel With {.Dock = DockStyle.Fill, .AutoScroll = True}
        _menuHost = New FlowLayoutPanel With {
            .Dock = DockStyle.Top,
            .AutoSize = True,
            .AutoSizeMode = AutoSizeMode.GrowAndShrink,
            .WrapContents = True,
            .FlowDirection = FlowDirection.LeftToRight,
            .BackColor = UiTheme.Card
        }
        scroller.Controls.Add(_menuHost)
        card.Controls.Add(tools)
        card.Controls.Add(_menuMessage)
        card.Controls.Add(scroller)
        card.Controls.SetChildIndex(scroller, 0)

        AddHandler searchButton.Click, Sub() ReloadMenu()
        AddHandler _search.KeyDown,
            Sub(sender, e)
                If e.KeyCode = Keys.Enter Then
                    ReloadMenu()
                    e.SuppressKeyPress = True
                End If
            End Sub
        AddHandler _category.SelectedIndexChanged,
            Sub()
                If Not _loadingFilters Then ReloadMenu()
            End Sub
        Return card
    End Function

    Private Function BuildOrderPanel() As Control
        Dim card As New Panel With {
            .Dock = DockStyle.Fill,
            .BackColor = UiTheme.Card,
            .Margin = New Padding(8, 0, 0, 0)
        }
        Dim header As Panel = UiTheme.MakeSectionHeader("Current Order")
        Dim body As New Panel With {
            .Dock = DockStyle.Fill,
            .BackColor = UiTheme.Card,
            .Padding = New Padding(12, 8, 12, 8)
        }
        _orderGrid = New DataGridView With {.Dock = DockStyle.Fill}
        UiTheme.StyleGrid(_orderGrid)
        _orderGrid.ReadOnly = False
        _orderGrid.EditMode = DataGridViewEditMode.EditProgrammatically
        _orderGrid.RowTemplate.Height = 36
        _orderGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        _orderGrid.Columns.Add(New DataGridViewTextBoxColumn With {.Name = "Item", .HeaderText = "Item", .FillWeight = 190})
        _orderGrid.Columns.Add(New DataGridViewTextBoxColumn With {.Name = "Quantity", .HeaderText = "Quantity", .FillWeight = 45})
        Dim priceColumn As New DataGridViewTextBoxColumn With {.Name = "Price", .HeaderText = "Unit price", .FillWeight = 62}
        priceColumn.DefaultCellStyle.Format = "₱#,##0.00"
        _orderGrid.Columns.Add(priceColumn)
        Dim subtotalColumn As New DataGridViewTextBoxColumn With {.Name = "Subtotal", .HeaderText = "Subtotal", .FillWeight = 62}
        subtotalColumn.DefaultCellStyle.Format = "₱#,##0.00"
        _orderGrid.Columns.Add(subtotalColumn)
        For Each column As DataGridViewColumn In _orderGrid.Columns
            If TypeOf column Is DataGridViewTextBoxColumn Then column.ReadOnly = True
        Next

        _totalLabel = New Label With {
            .Dock = DockStyle.Bottom,
            .Height = 40,
            .Font = New Font("Segoe UI", 16.0!, FontStyle.Bold),
            .ForeColor = UiTheme.TextDark,
            .TextAlign = ContentAlignment.MiddleRight,
            .Text = "Total  " & UiTheme.FormatMoney(0D)
        }
        _orderMessage = New Label With {
            .Dock = DockStyle.Bottom,
            .Height = 40,
            .ForeColor = UiTheme.Danger
        }
        Dim buttons As New TableLayoutPanel With {
            .Dock = DockStyle.Bottom,
            .Height = 48,
            .ColumnCount = 2,
            .RowCount = 1,
            .BackColor = UiTheme.Card,
            .Margin = New Padding(0),
            .Padding = New Padding(0)
        }
        buttons.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50.0!))
        buttons.ColumnStyles.Add(New ColumnStyle(SizeType.Percent, 50.0!))
        Dim orderActions As New FlowLayoutPanel With {
            .Dock = DockStyle.Fill,
            .FlowDirection = FlowDirection.LeftToRight,
            .WrapContents = False,
            .Margin = New Padding(0),
            .Padding = New Padding(0)
        }
        _decreaseButton = UiTheme.MakeSecondaryButton("−")
        _decreaseButton.Width = 42
        _decreaseButton.Enabled = False
        _increaseButton = UiTheme.MakeSecondaryButton("+")
        _increaseButton.Width = 42
        _increaseButton.Enabled = False
        _removeButton = UiTheme.MakeDangerButton("Remove")
        _removeButton.Enabled = False
        orderActions.Controls.Add(_decreaseButton)
        orderActions.Controls.Add(_increaseButton)
        orderActions.Controls.Add(_removeButton)

        Dim checkoutActions As New FlowLayoutPanel With {
            .Dock = DockStyle.Fill,
            .FlowDirection = FlowDirection.RightToLeft,
            .WrapContents = False,
            .Margin = New Padding(0),
            .Padding = New Padding(0)
        }
        _completeButton = UiTheme.MakePrimaryButton("Complete Sale")
        _completeButton.AutoSize = False
        _completeButton.Width = 168
        _completeButton.Height = 40
        _completeButton.Font = New Font("Segoe UI", 10.5!, FontStyle.Bold)
        Dim clearButton As Button = UiTheme.MakeSecondaryButton("Clear")
        clearButton.AutoSize = False
        clearButton.Width = 96
        clearButton.Height = 40
        checkoutActions.Controls.Add(_completeButton)
        checkoutActions.Controls.Add(clearButton)
        buttons.Controls.Add(orderActions, 0, 0)
        buttons.Controls.Add(checkoutActions, 1, 0)

        body.Controls.Add(buttons)
        body.Controls.Add(_totalLabel)
        body.Controls.Add(_orderMessage)
        body.Controls.Add(_orderGrid)
        body.Controls.SetChildIndex(_orderGrid, 0)
        card.Controls.Add(body)
        card.Controls.Add(header)

        AddHandler _orderGrid.SelectionChanged, AddressOf OrderSelectionChanged
        AddHandler _decreaseButton.Click, AddressOf DecreaseSelectedOrderLine
        AddHandler _increaseButton.Click, AddressOf IncreaseSelectedOrderLine
        AddHandler _removeButton.Click, AddressOf RemoveSelectedOrderLine
        AddHandler clearButton.Click, AddressOf ClearOrder
        AddHandler _completeButton.Click, AddressOf CompleteOrder
        Return card
    End Function

    Private Sub LoadCategories()
        _loadingFilters = True
        Dim selected As String = If(_category.SelectedIndex > 0, CStr(_category.SelectedItem), "")
        _category.Items.Clear()
        _category.Items.Add("All Categories")
        Try
            For Each category As String In SaleRepository.GetActiveCategories()
                _category.Items.Add(category)
            Next
        Catch ex As Exception
            _menuMessage.Text = ex.Message
            _menuMessage.ForeColor = UiTheme.Danger
        End Try
        Dim index As Integer = _category.Items.IndexOf(selected)
        _category.SelectedIndex = If(index >= 0, index, 0)
        _loadingFilters = False
    End Sub

    Private Sub ReloadMenu()
        ClearThumbs()
        _menuHost.Controls.Clear()
        _offers.Clear()
        Dim category As String = If(_category.SelectedIndex > 0, CStr(_category.SelectedItem), "")
        Dim offers As List(Of MenuOffer)
        Try
            offers = SaleRepository.GetOffers(_search.Text, category)
        Catch ex As Exception
            _menuMessage.ForeColor = UiTheme.Danger
            _menuMessage.Text = ex.Message
            Return
        End Try

        For Each offer As MenuOffer In offers
            _offers(offer.MenuItemId) = offer
            _menuHost.Controls.Add(MakeCard(offer))
            Dim line As SaleDraftLine = FindLine(offer.MenuItemId)
            If line IsNot Nothing Then line.Available = offer.CanMake
        Next
        _menuHost.Width = Math.Max(280, _menuHost.Parent.ClientSize.Width - 8)
        _menuMessage.ForeColor = UiTheme.TextMuted
        _menuMessage.Text = If(offers.Count = 0, "No active menu items match this search.", offers.Count.ToString() & " menu items")
        BindOrder()
    End Sub

    Private Function MakeCard(offer As MenuOffer) As Control
        Dim card As New Panel With {
            .Width = 250,
            .Height = 168,
            .Margin = New Padding(0, 0, 8, 8),
            .BackColor = Color.FromArgb(236, 236, 236),
            .Padding = New Padding(8)
        }
        Dim picture As New PictureBox With {
            .Location = New Point(8, 8),
            .Size = New Size(64, 64),
            .SizeMode = PictureBoxSizeMode.Zoom,
            .Image = LoadThumb(offer.ImagePath)
        }
        Dim nameLabel As New Label With {
            .Location = New Point(80, 8),
            .Size = New Size(156, 22),
            .Font = New Font("Segoe UI", 10.0!, FontStyle.Bold),
            .Text = offer.Name
        }
        Dim categoryLabel As New Label With {
            .Location = New Point(80, 30),
            .Size = New Size(156, 18),
            .ForeColor = UiTheme.TextMuted,
            .Text = offer.Category
        }
        Dim priceLabel As New Label With {
            .Location = New Point(80, 50),
            .Size = New Size(156, 20),
            .Text = UiTheme.FormatMoney(offer.SellingPrice)
        }
        Dim stockLabel As New Label With {
            .Location = New Point(8, 80),
            .Size = New Size(230, 20),
            .ForeColor = If(offer.IsAvailable, UiTheme.Success, UiTheme.Danger),
            .Text = If(offer.IsAvailable, "Available  ·  " & offer.CanMake.ToString() & " can be made", "Unavailable")
        }
        Dim quantity As New NumericUpDown With {
            .Location = New Point(8, 112),
            .Width = 70,
            .Minimum = 1D,
            .Maximum = Math.Max(1, offer.CanMake),
            .Value = 1D
        }
        Dim addButton As Button = UiTheme.MakeButton("Add to order")
        addButton.Location = New Point(88, 110)
        addButton.Enabled = offer.IsAvailable
        Dim current As MenuOffer = offer
        Dim stepper As NumericUpDown = quantity
        AddHandler addButton.Click, Sub() AddToOrder(current, Decimal.ToInt32(stepper.Value))
        card.Controls.Add(picture)
        card.Controls.Add(nameLabel)
        card.Controls.Add(categoryLabel)
        card.Controls.Add(priceLabel)
        card.Controls.Add(stockLabel)
        card.Controls.Add(quantity)
        card.Controls.Add(addButton)
        UiTheme.StyleInputs(card)
        Return card
    End Function

    Private Sub AddToOrder(offer As MenuOffer, quantity As Integer)
        _orderMessage.ForeColor = UiTheme.Danger
        _orderMessage.Text = ""
        If quantity < 1 Then Return
        Dim line As SaleDraftLine = FindLine(offer.MenuItemId)
        Dim nextQuantity As Integer = quantity
        If line IsNot Nothing Then nextQuantity = line.Quantity + quantity
        If nextQuantity > offer.CanMake Then
            _orderMessage.Text = offer.Name & " only has stock for " & offer.CanMake.ToString() & "."
            Return
        End If
        If line Is Nothing Then
            _order.Add(New SaleDraftLine With {
                .MenuItemId = offer.MenuItemId,
                .ItemName = offer.Name,
                .UnitPrice = offer.SellingPrice,
                .Quantity = quantity,
                .Available = offer.CanMake
            })
        Else
            line.Quantity = nextQuantity
            line.Available = offer.CanMake
            line.UnitPrice = offer.SellingPrice
        End If
        BindOrder()
    End Sub

    Private Function SelectedOrderLine() As SaleDraftLine
        If _orderGrid Is Nothing OrElse _orderGrid.SelectedRows.Count = 0 Then Return Nothing
        Return TryCast(_orderGrid.SelectedRows(0).Tag, SaleDraftLine)
    End Function

    Private Sub OrderSelectionChanged(sender As Object, e As EventArgs)
        Dim hasSelection As Boolean = SelectedOrderLine() IsNot Nothing AndAlso Not _saving
        _decreaseButton.Enabled = hasSelection
        _increaseButton.Enabled = hasSelection
        _removeButton.Enabled = hasSelection
    End Sub

    Private Sub DecreaseSelectedOrderLine(sender As Object, e As EventArgs)
        Dim line As SaleDraftLine = SelectedOrderLine()
        If line Is Nothing OrElse _saving Then Return
        If line.Quantity <= 1 Then
            _order.Remove(line)
        Else
            line.Quantity -= 1
        End If
        BindOrder()
    End Sub

    Private Sub IncreaseSelectedOrderLine(sender As Object, e As EventArgs)
        Dim line As SaleDraftLine = SelectedOrderLine()
        If line Is Nothing OrElse _saving Then Return
        If line.Quantity + 1 > line.Available Then
            _orderMessage.Text = line.ItemName & " only has stock for " & line.Available.ToString() & "."
            Return
        End If
        line.Quantity += 1
        BindOrder()
    End Sub

    Private Sub RemoveSelectedOrderLine(sender As Object, e As EventArgs)
        Dim line As SaleDraftLine = SelectedOrderLine()
        If line Is Nothing OrElse _saving Then Return
        _order.Remove(line)
        BindOrder()
    End Sub

    Private Sub ClearOrder(sender As Object, e As EventArgs)
        If _saving OrElse _order.Count = 0 Then Return
        If Not UiTheme.Confirm(FindForm(), "Clear the current order?") Then
            Return
        End If
        _order.Clear()
        _orderMessage.Text = ""
        BindOrder()
    End Sub

    Private Sub CompleteOrder(sender As Object, e As EventArgs)
        _orderMessage.Text = ""
        If _order.Count = 0 Then
            _orderMessage.Text = "Add at least one item to the order."
            Return
        End If
        If Not Session.IsLoggedIn Then
            _orderMessage.Text = "Log in before completing a sale."
            Return
        End If

        _saving = True
        _completeButton.Enabled = False
        Dim savedSaleId As Integer = 0
        Try
            Dim result As CompletedSale = SaleRepository.CompleteSale(Session.CurrentUser.UserId, _order)
            savedSaleId = result.SaleId
            _order.Clear()
            _taxLoaded = False
            BindOrder()
            LoadCategories()
            ReloadMenu()
            _orderMessage.ForeColor = UiTheme.Success
            _orderMessage.Text = "Sale " & result.SaleId.ToString() & " saved. Total " &
                UiTheme.FormatMoney(result.TotalAmount) &
                If(result.TaxAmount > 0D, " (includes " & UiTheme.FormatMoney(result.TaxAmount) & " tax)", "") &
                ". COGS " & UiTheme.FormatMoney(result.CogsAmount) & "."
        Catch ex As Exception
            _orderMessage.ForeColor = UiTheme.Danger
            _orderMessage.Text = ex.Message
            ReloadMenu()
        Finally
            _saving = False
            _completeButton.Enabled = True
        End Try

        If savedSaleId > 0 Then
            Dim answer As DialogResult = MessageBox.Show(FindForm(),
                "Sale saved. Print the receipt (" & ReceiptPrinter.ReceiptNumber(savedSaleId) & ")?",
                "Receipt", MessageBoxButtons.YesNo, MessageBoxIcon.Question)
            If answer = DialogResult.Yes Then ReceiptPrinter.ShowPreview(FindForm(), savedSaleId)
        End If
    End Sub

    ''' <summary>The tax rate is read once, then again after each sale (it only changes in Settings).</summary>
    Private Sub LoadTaxRate()
        Try
            _taxRate = SettingsRepository.GetTaxRate()
        Catch ex As Exception
            Debug.WriteLine("TAX RATE READ ERROR: " & ex.ToString())
            _taxRate = 0D
        End Try
        _taxLoaded = True
    End Sub

    Private Sub BindOrder()
        Dim selectedId As Integer = 0
        Dim selected As SaleDraftLine = SelectedOrderLine()
        If selected IsNot Nothing Then selectedId = selected.MenuItemId
        _orderGrid.Rows.Clear()
        Dim total As Decimal = 0D
        Dim selectedIndex As Integer = -1
        For Each line As SaleDraftLine In _order
            Dim rowIndex As Integer = _orderGrid.Rows.Add(line.ItemName, line.Quantity, line.UnitPrice, line.Subtotal)
            _orderGrid.Rows(rowIndex).Tag = line
            If line.MenuItemId = selectedId Then selectedIndex = rowIndex
            total += line.Subtotal
        Next
        If selectedIndex >= 0 Then
            _orderGrid.Rows(selectedIndex).Selected = True
        ElseIf _orderGrid.Rows.Count > 0 Then
            _orderGrid.Rows(0).Selected = True
        End If
        If Not _taxLoaded Then LoadTaxRate()
        If _taxRate > 0D Then
            Dim tax As Decimal = TaxCalculator.TaxFor(total, _taxRate)
            _totalLabel.Font = _totalFontTax
            _totalLabel.Height = 78
            _totalLabel.Text =
                "Subtotal  " & UiTheme.FormatMoney(total) & vbCrLf &
                "Tax (" & _taxRate.ToString("0.##") & "%)  " & UiTheme.FormatMoney(tax) & vbCrLf &
                "Total  " & UiTheme.FormatMoney(total + tax)
        Else
            _totalLabel.Font = _totalFontPlain
            _totalLabel.Height = 40
            _totalLabel.Text = "Total  " & UiTheme.FormatMoney(total)
        End If
        OrderSelectionChanged(Nothing, EventArgs.Empty)
    End Sub

    Private Function FindLine(menuItemId As Integer) As SaleDraftLine
        For Each line As SaleDraftLine In _order
            If line.MenuItemId = menuItemId Then Return line
        Next
        Return Nothing
    End Function

    Private Function LoadThumb(storedPath As String) As Image
        Dim fullPath As String = MenuImageStore.Resolve(storedPath)
        If fullPath = "" OrElse Not File.Exists(fullPath) Then Return _blank
        Try
            Using stream As New FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
                Using source As Image = Image.FromStream(stream)
                    Dim copy As New Bitmap(source)
                    _thumbs.Add(copy)
                    Return copy
                End Using
            End Using
        Catch
            Return _blank
        End Try
    End Function

    Private Sub ClearThumbs()
        For Each thumb As Image In _thumbs
            thumb.Dispose()
        Next
        _thumbs.Clear()
    End Sub

    Private Shared Function CreateBlank() As Image
        Dim bitmap As New Bitmap(64, 64)
        Using graphics As Graphics = Graphics.FromImage(bitmap)
            graphics.Clear(UiTheme.InputFill)
        End Using
        Return bitmap
    End Function

End Class
