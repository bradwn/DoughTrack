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
    Private ReadOnly _order As New List(Of SaleDraftLine)
    Private ReadOnly _thumbs As New List(Of Image)
    Private ReadOnly _blank As Image
    Private _offers As New Dictionary(Of Integer, MenuOffer)
    Private _loadingFilters As Boolean
    Private _saving As Boolean

    Public Sub New()
        Dock = DockStyle.Fill
        BackColor = UiTheme.Content
        Padding = New Padding(4)
        _blank = CreateBlank()

        Dim split As New SplitContainer With {
            .Dock = DockStyle.Fill,
            .SplitterWidth = 8,
            .BackColor = UiTheme.Content
        }

        split.Panel1.Controls.Add(BuildMenuPanel())
        split.Panel2.Controls.Add(BuildOrderPanel())
        Controls.Add(split)
        AddHandler HandleCreated, Sub() LayoutSalesSplit(split)
        AddHandler split.SizeChanged, Sub() LayoutSalesSplit(split)
        AddHandler split.Panel1.Resize, Sub() LayoutMenuCards()
        AddHandler split.Panel2.Resize, Sub() LayoutOrderColumns()
        AddHandler Disposed, Sub() ClearThumbs()

        UiTheme.StyleInputs(Me)
        LoadCategories()
        ReloadMenu()
        BindOrder()
    End Sub

    Private Sub LayoutSalesSplit(split As SplitContainer)
        If split.IsDisposed OrElse split.Width < 720 Then Return
        split.Panel1MinSize = 360
        split.Panel2MinSize = Math.Min(380, split.Width - split.Panel1MinSize - split.SplitterWidth)
        Dim desired As Integer = CInt(split.Width * 0.55R)
        Dim distance As Integer = Math.Max(split.Panel1MinSize,
                                            Math.Min(desired, split.Width - split.Panel2MinSize - split.SplitterWidth))
        split.SplitterDistance = distance
    End Sub

    Private Sub LayoutOrderColumns()
        If _orderGrid Is Nothing OrElse _orderGrid.IsDisposed Then Return
        Dim scale As Single = UiTheme.CurrentScale
        _orderGrid.Columns("Decrease").Width = Math.Max(36, CInt(Math.Round(36 * scale)))
        _orderGrid.Columns("Increase").Width = Math.Max(36, CInt(Math.Round(36 * scale)))
        _orderGrid.Columns("Remove").Width = Math.Max(60, CInt(Math.Round(66 * scale)))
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
        _search = New TextBox With {.Width = 300, .Font = New Font("Segoe UI", 10.5!)}
        _category = New ComboBox With {.Width = 190, .DropDownStyle = ComboBoxStyle.DropDownList, .Font = New Font("Segoe UI", 10.5!)}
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
        AddHandler scroller.Resize, Sub() LayoutMenuCards()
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
        _orderGrid.RowTemplate.Height = 42
        _orderGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        _orderGrid.DefaultCellStyle.Padding = New Padding(6, 0, 6, 0)
        _orderGrid.ColumnHeadersDefaultCellStyle.Padding = New Padding(6, 0, 6, 0)
        _orderGrid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False
        _orderGrid.DefaultCellStyle.WrapMode = DataGridViewTriState.False
        _orderGrid.Columns.Add(New DataGridViewTextBoxColumn With {
            .Name = "Item", .HeaderText = "Item", .FillWeight = 145, .MinimumWidth = 100
        })
        _orderGrid.Columns.Add(New DataGridViewTextBoxColumn With {
            .Name = "Quantity", .HeaderText = "Qty", .FillWeight = 42, .MinimumWidth = 48
        })
        Dim priceColumn As New DataGridViewTextBoxColumn With {
            .Name = "Price", .HeaderText = "Price", .FillWeight = 75, .MinimumWidth = 78
        }
        priceColumn.DefaultCellStyle.Format = "₱#,##0.00"
        priceColumn.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        _orderGrid.Columns.Add(priceColumn)
        Dim subtotalColumn As New DataGridViewTextBoxColumn With {
            .Name = "Subtotal", .HeaderText = "Total", .FillWeight = 80, .MinimumWidth = 78
        }
        subtotalColumn.DefaultCellStyle.Format = "₱#,##0.00"
        subtotalColumn.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        _orderGrid.Columns.Add(subtotalColumn)
        _orderGrid.Columns.Add(New DataGridViewButtonColumn With {
            .Name = "Decrease", .HeaderText = "", .Text = "−", .UseColumnTextForButtonValue = True,
            .AutoSizeMode = DataGridViewAutoSizeColumnMode.None, .Width = 36, .MinimumWidth = 36, .FlatStyle = FlatStyle.Flat
        })
        _orderGrid.Columns.Add(New DataGridViewButtonColumn With {
            .Name = "Increase", .HeaderText = "", .Text = "+", .UseColumnTextForButtonValue = True,
            .AutoSizeMode = DataGridViewAutoSizeColumnMode.None, .Width = 36, .MinimumWidth = 36, .FlatStyle = FlatStyle.Flat
        })
        _orderGrid.Columns.Add(New DataGridViewButtonColumn With {
            .Name = "Remove", .HeaderText = "", .Text = "Remove", .UseColumnTextForButtonValue = True,
            .AutoSizeMode = DataGridViewAutoSizeColumnMode.None, .Width = 66, .MinimumWidth = 66, .FlatStyle = FlatStyle.Flat
        })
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
        Dim buttons As New FlowLayoutPanel With {
            .Dock = DockStyle.Bottom,
            .Height = 46,
            .FlowDirection = FlowDirection.RightToLeft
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
        buttons.Controls.Add(_completeButton)
        buttons.Controls.Add(clearButton)

        body.Controls.Add(buttons)
        body.Controls.Add(_totalLabel)
        body.Controls.Add(_orderMessage)
        body.Controls.Add(_orderGrid)
        body.Controls.SetChildIndex(_orderGrid, 0)
        card.Controls.Add(body)
        card.Controls.Add(header)

        AddHandler _orderGrid.CellContentClick, AddressOf OrderClick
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
        LayoutMenuCards()
        _menuMessage.ForeColor = UiTheme.TextMuted
        _menuMessage.Text = If(offers.Count = 0, "No active menu items match this search.", offers.Count.ToString() & " menu items")
        BindOrder()
    End Sub

    Private Sub LayoutMenuCards()
        If _menuHost Is Nothing OrElse _menuHost.Parent Is Nothing Then Return
        Dim availableWidth As Integer = Math.Max(260, _menuHost.Parent.ClientSize.Width)
        Dim scale As Single = UiTheme.CurrentScale
        Dim gap As Integer = 8
        Dim targetWidth As Integer = Math.Max(280, CInt(Math.Round(300 * scale)))
        Dim columns As Integer = Math.Max(1, Math.Min(3, (availableWidth + gap) \ (targetWidth + gap)))
        Dim cardWidth As Integer = Math.Max(250, Math.Min(440, (availableWidth - gap * columns) \ columns))
        Dim cardHeight As Integer = Math.Max(188, CInt(Math.Round(190 * scale)))
        _menuHost.Width = availableWidth
        For Each card As Control In _menuHost.Controls
            card.SetBounds(card.Left, card.Top, cardWidth, cardHeight)
        Next
    End Sub

    Private Function MakeCard(offer As MenuOffer) As Control
        Dim card As New Panel With {
            .Width = 300,
            .Height = 190,
            .Margin = New Padding(0, 0, 8, 8),
            .BackColor = Color.White,
            .BorderStyle = BorderStyle.FixedSingle
        }
        Dim picture As New PictureBox With {
            .Location = New Point(12, 12),
            .Size = New Size(80, 80),
            .SizeMode = PictureBoxSizeMode.Zoom,
            .Image = LoadThumb(offer.ImagePath)
        }
        Dim nameLabel As New Label With {
            .Location = New Point(104, 12),
            .Size = New Size(180, 28),
            .Font = New Font("Segoe UI", 12.0!, FontStyle.Bold),
            .AutoEllipsis = True,
            .Text = offer.Name
        }
        Dim priceLabel As New Label With {
            .Location = New Point(104, 45),
            .Size = New Size(180, 28),
            .Font = New Font("Segoe UI", 12.0!, FontStyle.Bold),
            .Text = UiTheme.FormatMoney(offer.SellingPrice)
        }
        Dim stockLabel As New Label With {
            .Location = New Point(12, 102),
            .Size = New Size(276, 22),
            .Font = New Font("Segoe UI", 10.5!, FontStyle.Bold),
            .ForeColor = If(offer.IsAvailable, UiTheme.Success, UiTheme.Danger),
            .AutoEllipsis = True,
            .Text = If(offer.IsAvailable, "Available  ·  " & offer.CanMake.ToString() & " in stock", "Unavailable")
        }
        Dim quantity As New NumericUpDown With {
            .Location = New Point(12, 142),
            .Width = 78,
            .Minimum = 1D,
            .Maximum = Math.Max(1, offer.CanMake),
            .Value = 1D
        }
        Dim addButton As Button = UiTheme.MakeButton("Add to order")
        addButton.AutoSize = False
        addButton.Location = New Point(100, 140)
        addButton.Size = New Size(188, 38)
        addButton.Enabled = offer.IsAvailable
        Dim current As MenuOffer = offer
        Dim stepper As NumericUpDown = quantity
        AddHandler addButton.Click, Sub() AddToOrder(current, Decimal.ToInt32(stepper.Value))
        card.Controls.Add(picture)
        card.Controls.Add(nameLabel)
        card.Controls.Add(priceLabel)
        card.Controls.Add(stockLabel)
        card.Controls.Add(quantity)
        card.Controls.Add(addButton)
        AddHandler card.Resize,
            Sub() LayoutMenuCard(card, picture, nameLabel, priceLabel, stockLabel, quantity, addButton)
        LayoutMenuCard(card, picture, nameLabel, priceLabel, stockLabel, quantity, addButton)
        UiTheme.StyleInputs(card)
        Return card
    End Function

    Private Shared Sub LayoutMenuCard(card As Panel, picture As PictureBox, nameLabel As Label,
                                      priceLabel As Label, stockLabel As Label,
                                      quantity As NumericUpDown, addButton As Button)
        Dim scale As Single = UiTheme.CurrentScale
        Dim inset As Integer = Math.Max(10, CInt(Math.Round(12 * scale)))
        Dim imageSize As Integer = CInt(Math.Round(80 * scale))
        Dim textLeft As Integer = inset + imageSize + Math.Max(8, CInt(Math.Round(12 * scale)))
        Dim textWidth As Integer = Math.Max(80, card.ClientSize.Width - textLeft - inset)
        Dim controlHeight As Integer = Math.Max(34, CInt(Math.Round(38 * scale)))
        Dim quantityWidth As Integer = Math.Max(68, CInt(Math.Round(78 * scale)))
        Dim buttonY As Integer = card.ClientSize.Height - inset - controlHeight
        picture.SetBounds(inset, inset, imageSize, imageSize)
        nameLabel.SetBounds(textLeft, inset, textWidth, Math.Max(26, CInt(Math.Round(28 * scale))))
        priceLabel.SetBounds(textLeft, inset + CInt(Math.Round(34 * scale)), textWidth, Math.Max(26, CInt(Math.Round(28 * scale))))
        stockLabel.SetBounds(inset, inset + imageSize + Math.Max(6, CInt(Math.Round(10 * scale))),
                             Math.Max(80, card.ClientSize.Width - inset * 2), Math.Max(22, CInt(Math.Round(24 * scale))))
        quantity.SetBounds(inset, buttonY, quantityWidth, controlHeight)
        addButton.SetBounds(inset + quantityWidth + 8, buttonY,
                            Math.Max(100, card.ClientSize.Width - (inset * 2 + quantityWidth + 8)), controlHeight)
    End Sub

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

    Private Sub OrderClick(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex < 0 OrElse _saving Then Return
        Dim line As SaleDraftLine = TryCast(_orderGrid.Rows(e.RowIndex).Tag, SaleDraftLine)
        If line Is Nothing Then Return
        Dim columnName As String = _orderGrid.Columns(e.ColumnIndex).Name
        _orderMessage.Text = ""
        If columnName = "Remove" Then
            _order.Remove(line)
        ElseIf columnName = "Decrease" Then
            If line.Quantity <= 1 Then
                _order.Remove(line)
            Else
                line.Quantity -= 1
            End If
        ElseIf columnName = "Increase" Then
            If line.Quantity + 1 > line.Available Then
                _orderMessage.Text = line.ItemName & " only has stock for " & line.Available.ToString() & "."
                Return
            End If
            line.Quantity += 1
        Else
            Return
        End If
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
        Try
            Dim result As CompletedSale = SaleRepository.CompleteSale(Session.CurrentUser.UserId, _order)
            _order.Clear()
            BindOrder()
            LoadCategories()
            ReloadMenu()
            _orderMessage.ForeColor = UiTheme.Success
            _orderMessage.Text = "Sale " & result.SaleId.ToString() & " saved. Total " &
                UiTheme.FormatMoney(result.TotalAmount) & ". COGS " & UiTheme.FormatMoney(result.CogsAmount) & "."
        Catch ex As Exception
            _orderMessage.ForeColor = UiTheme.Danger
            _orderMessage.Text = ex.Message
            ReloadMenu()
        Finally
            _saving = False
            _completeButton.Enabled = True
        End Try
    End Sub

    Private Sub BindOrder()
        _orderGrid.Rows.Clear()
        Dim total As Decimal = 0D
        For Each line As SaleDraftLine In _order
            Dim rowIndex As Integer = _orderGrid.Rows.Add(line.ItemName, line.Quantity, line.UnitPrice, line.Subtotal)
            _orderGrid.Rows(rowIndex).Tag = line
            total += line.Subtotal
        Next
        _totalLabel.Text = "Total  " & UiTheme.FormatMoney(total)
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
