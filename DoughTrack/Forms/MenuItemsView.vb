Imports System.IO
Imports DoughTrack.Data
Imports DoughTrack.Helpers
Imports DoughTrack.Models

''' <summary>
''' Menu list on the left; clicking an item opens its details, commands, and recipe
''' in a dedicated panel on the right side of the page.
''' </summary>
Public Class MenuItemsView
    Inherits UserControl

    Private ReadOnly _split As SplitContainer
    Private ReadOnly _search As TextBox
    Private ReadOnly _category As ComboBox
    Private ReadOnly _message As Label
    Private ReadOnly _grid As DataGridView
    Private ReadOnly _thumbs As New List(Of Image)
    Private ReadOnly _blank As Image

    ' Right-side detail & commands panel controls
    Private ReadOnly _detailTitle As Label
    Private ReadOnly _detailPreview As PictureBox
    Private ReadOnly _detailName As Label
    Private ReadOnly _detailMeta As Label
    Private ReadOnly _detailRule As Label
    Private ReadOnly _detailStatusBtn As Button
    Private ReadOnly _detailEditBtn As Button
    Private ReadOnly _recipe As RecipeEditor
    Private ReadOnly _rightCard As Panel
    Private ReadOnly _editorHost As Panel

    Private _selectedItem As MenuItem
    Private _loadingFilters As Boolean

    Public Sub New()
        Dock = DockStyle.Fill
        BackColor = UiTheme.Content
        Padding = New Padding(4)
        _blank = CreateBlank()

        _split = New SplitContainer With {
            .Dock = DockStyle.Fill,
            .Size = New Size(900, 600),
            .SplitterWidth = 8,
            .BackColor = UiTheme.Content,
            .Panel1MinSize = 260,
            .Panel2MinSize = 440,
            .Panel2Collapsed = True
        }

        ' ---- Left Panel: Menu Items List ----
        Dim leftCard As New Panel With {
            .Dock = DockStyle.Fill,
            .BackColor = UiTheme.Card,
            .Padding = New Padding(12)
        }

        Dim tools As New FlowLayoutPanel With {
            .Dock = DockStyle.Top,
            .Height = 46,
            .WrapContents = False,
            .FlowDirection = FlowDirection.LeftToRight,
            .Padding = New Padding(0, 0, 0, 6)
        }
        _search = New TextBox With {.Width = 220}
        _category = New ComboBox With {
            .DropDownStyle = ComboBoxStyle.DropDownList,
            .Width = 170
        }
        Dim searchButton As Button = UiTheme.MakeButton("Search")
        Dim addButton As Button = UiTheme.MakeButton("Add Menu Item")
        tools.Controls.Add(_search)
        tools.Controls.Add(_category)
        tools.Controls.Add(searchButton)
        tools.Controls.Add(addButton)
        UiTheme.SetCue(_search, "Search name or ID...")

        _message = New Label With {
            .Dock = DockStyle.Bottom,
            .Height = 26,
            .ForeColor = UiTheme.TextMuted,
            .TextAlign = ContentAlignment.MiddleLeft
        }

        _grid = New DataGridView With {.Dock = DockStyle.Fill}
        UiTheme.StyleGrid(_grid)
        _grid.ReadOnly = True
        _grid.RowTemplate.Height = 58
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
        BuildColumns()

        leftCard.Controls.Add(tools)
        leftCard.Controls.Add(_message)
        leftCard.Controls.Add(_grid)
        leftCard.Controls.SetChildIndex(_grid, 0)
        _split.Panel1.Controls.Add(leftCard)

        ' ---- Right Panel: Item Details & Commands ----
        _rightCard = New Panel With {
            .Dock = DockStyle.Fill,
            .BackColor = UiTheme.Card
        }
        _editorHost = New Panel With {
            .Dock = DockStyle.Fill,
            .BackColor = UiTheme.Card,
            .Visible = False
        }

        Dim rightHeader As New Panel With {
            .Dock = DockStyle.Top,
            .Height = 42,
            .BackColor = UiTheme.CardHeader
        }
        _detailTitle = New Label With {
            .Text = "Item Details",
            .Dock = DockStyle.Fill,
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 12.0!, FontStyle.Bold),
            .TextAlign = ContentAlignment.MiddleLeft,
            .Padding = New Padding(14, 0, 8, 0)
        }
        Dim closeDetailBtn As New Button With {
            .Text = "✕",
            .Dock = DockStyle.Right,
            .Width = 42,
            .FlatStyle = FlatStyle.Flat,
            .BackColor = UiTheme.CardHeader,
            .ForeColor = Color.White,
            .Font = New Font("Segoe UI", 11.5!, FontStyle.Bold),
            .Cursor = Cursors.Hand,
            .UseVisualStyleBackColor = False
        }
        closeDetailBtn.FlatAppearance.BorderSize = 0
        closeDetailBtn.FlatAppearance.MouseOverBackColor = UiTheme.Danger
        rightHeader.Controls.Add(_detailTitle)
        rightHeader.Controls.Add(closeDetailBtn)

        Dim rightBody As New Panel With {
            .Dock = DockStyle.Fill,
            .BackColor = UiTheme.Card,
            .Padding = New Padding(12)
        }

        Dim infoRow As New Panel With {
            .Dock = DockStyle.Top,
            .Height = 132
        }
        _detailPreview = New PictureBox With {
            .Dock = DockStyle.Left,
            .Width = 124,
            .SizeMode = PictureBoxSizeMode.Zoom,
            .BackColor = UiTheme.Content
        }
        Dim infoTextPanel As New Panel With {
            .Dock = DockStyle.Fill,
            .Padding = New Padding(14, 2, 0, 2)
        }
        _detailName = New Label With {
            .Dock = DockStyle.Top,
            .Height = 30,
            .Font = New Font("Segoe UI", 14.0!, FontStyle.Bold),
            .ForeColor = UiTheme.TextDark
        }
        _detailMeta = New Label With {
            .Dock = DockStyle.Top,
            .Height = 52,
            .Font = New Font("Segoe UI", 11.0!),
            .ForeColor = UiTheme.TextDark
        }
        _detailRule = New Label With {
            .Dock = DockStyle.Fill,
            .Font = New Font("Segoe UI", 9.5!),
            .ForeColor = UiTheme.TextMuted
        }
        infoTextPanel.Controls.Add(_detailRule)
        infoTextPanel.Controls.Add(_detailMeta)
        infoTextPanel.Controls.Add(_detailName)
        infoRow.Controls.Add(_detailPreview)
        infoRow.Controls.Add(infoTextPanel)
        infoRow.Controls.SetChildIndex(infoTextPanel, 0)

        Dim commandBar As New FlowLayoutPanel With {
            .Dock = DockStyle.Top,
            .Height = 48,
            .FlowDirection = FlowDirection.LeftToRight,
            .WrapContents = False,
            .Padding = New Padding(0, 6, 0, 6)
        }
        _detailEditBtn = UiTheme.MakePrimaryButton("Edit Item")
        _detailEditBtn.Margin = New Padding(0, 0, 8, 0)
        _detailStatusBtn = UiTheme.MakeDangerButton("Deactivate")
        _detailStatusBtn.Margin = New Padding(0, 0, 8, 0)
        commandBar.Controls.Add(_detailEditBtn)
        commandBar.Controls.Add(_detailStatusBtn)

        Dim recipeHeader As New Label With {
            .Dock = DockStyle.Top,
            .Height = 30,
            .Font = New Font("Segoe UI", 11.5!, FontStyle.Bold),
            .ForeColor = UiTheme.TextDark,
            .Text = "Recipe Ingredients & Supplies",
            .TextAlign = ContentAlignment.MiddleLeft
        }

        _recipe = New RecipeEditor()

        rightBody.Controls.Add(infoRow)
        rightBody.Controls.Add(commandBar)
        rightBody.Controls.Add(recipeHeader)
        rightBody.Controls.Add(_recipe)
        rightBody.Controls.SetChildIndex(_recipe, 0)

        _rightCard.Controls.Add(rightBody)
        _rightCard.Controls.Add(rightHeader)
        _split.Panel2.Controls.Add(_rightCard)
        _split.Panel2.Controls.Add(_editorHost)
        _split.Panel2.Controls.SetChildIndex(_editorHost, 0)

        Controls.Add(_split)

        AddHandler searchButton.Click, Sub() ReloadGrid()
        AddHandler addButton.Click, AddressOf AddItem
        AddHandler _search.KeyDown,
            Sub(sender, e)
                If e.KeyCode = Keys.Enter Then
                    ReloadGrid()
                    e.SuppressKeyPress = True
                End If
            End Sub
        AddHandler _category.SelectedIndexChanged,
            Sub()
                If Not _loadingFilters Then ReloadGrid()
            End Sub
        AddHandler _grid.CellClick, AddressOf GridCellClick
        AddHandler closeDetailBtn.Click, Sub() CloseDetailPane()
        AddHandler _detailEditBtn.Click, AddressOf EditSelectedItem
        AddHandler _detailStatusBtn.Click, AddressOf ToggleSelectedStatus
        AddHandler Disposed,
            Sub()
                _grid.Rows.Clear()
                ClearThumbs()
                _blank.Dispose()
                Dim prev As Image = _detailPreview.Image
                _detailPreview.Image = Nothing
                If prev IsNot Nothing Then prev.Dispose()
            End Sub

        UiTheme.StyleInputs(Me)
        LoadCategories()
        ReloadGrid()
    End Sub

    Private Sub BuildColumns()
        Dim imageColumn As New DataGridViewImageColumn With {
            .Name = "Image",
            .HeaderText = "Image",
            .ImageLayout = DataGridViewImageCellLayout.Zoom,
            .AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
            .Width = 72
        }
        imageColumn.ReadOnly = True
        _grid.Columns.Add(imageColumn)
        _grid.Columns.Add(DataColumn("MenuItem", "Menu Item", 170))
        _grid.Columns.Add(DataColumn("Category", "Category", 100))
        Dim price As DataGridViewTextBoxColumn = DataColumn("Price", "Selling Price", 90)
        price.DefaultCellStyle.Format = "₱#,##0.00"
        price.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight
        _grid.Columns.Add(price)
        _grid.Columns.Add(DataColumn("Status", "Status", 80))
    End Sub

    Private Sub LoadCategories()
        _loadingFilters = True
        Dim selected As String = ""
        If _category.SelectedIndex > 0 Then selected = CStr(_category.SelectedItem)
        _category.Items.Clear()
        _category.Items.Add("All Categories")
        Try
            For Each category As String In MenuItemRepository.GetCategories()
                _category.Items.Add(category)
            Next
            _message.ForeColor = UiTheme.TextMuted
        Catch ex As Exception
            _message.ForeColor = UiTheme.Danger
            _message.Text = ex.Message
        End Try
        Dim index As Integer = _category.Items.IndexOf(selected)
        _category.SelectedIndex = If(index >= 0, index, 0)
        _loadingFilters = False
    End Sub

    Private Sub ReloadGrid(Optional keepSelectedId As Integer = 0)
        _grid.Rows.Clear()
        ClearThumbs()
        Dim category As String = ""
        If _category.SelectedIndex > 0 Then category = CStr(_category.SelectedItem)

        Dim items As List(Of MenuItem)
        Try
            items = MenuItemRepository.Search(_search.Text, category)
        Catch ex As Exception
            _message.ForeColor = UiTheme.Danger
            _message.Text = ex.Message
            Return
        End Try

        Dim targetRow As Integer = -1
        For Each item As MenuItem In items
            Dim thumb As Image = LoadThumb(item.ImagePath)
            Dim rowIndex As Integer = _grid.Rows.Add(
                thumb,
                item.MenuItemName,
                item.Category,
                item.SellingPrice,
                item.Status)
            _grid.Rows(rowIndex).Tag = item
            If item.Status <> "Active" Then
                _grid.Rows(rowIndex).DefaultCellStyle.ForeColor = UiTheme.TextMuted
                _grid.Rows(rowIndex).Cells("Status").Style.ForeColor = UiTheme.Danger
            End If
            If keepSelectedId > 0 AndAlso item.MenuItemId = keepSelectedId Then
                targetRow = rowIndex
            End If
        Next

        _message.ForeColor = UiTheme.TextMuted
        If items.Count = 0 Then
            _message.Text = "No menu items match this search."
        Else
            _message.Text = items.Count.ToString() & If(items.Count = 1, " menu item", " menu items") & "  ·  Click an item to open details & commands"
        End If

        If targetRow >= 0 Then
            _grid.Rows(targetRow).Selected = True
            Dim refreshed As MenuItem = TryCast(_grid.Rows(targetRow).Tag, MenuItem)
            If refreshed IsNot Nothing Then OpenDetailPane(refreshed)
        ElseIf keepSelectedId > 0 Then
            CloseDetailPane()
        End If
    End Sub

    Private Sub GridCellClick(sender As Object, e As DataGridViewCellEventArgs)
        If e.RowIndex < 0 Then Return
        Dim item As MenuItem = TryCast(_grid.Rows(e.RowIndex).Tag, MenuItem)
        If item Is Nothing Then Return
        OpenDetailPane(item)
    End Sub

    Private Sub OpenDetailPane(item As MenuItem)
        _selectedItem = item
        If _split.Panel2Collapsed Then
            _split.Panel2Collapsed = False
            Dim half As Integer = Math.Max(340, _split.Width \ 2)
            If half < _split.Width - 280 Then
                _split.SplitterDistance = half
            End If
        End If

        Dim current As MenuItem
        Dim lines As List(Of RecipeLine)
        Dim sold As Integer
        Try
            current = MenuItemRepository.GetById(item.MenuItemId)
            If current Is Nothing Then
                _detailName.Text = "Item no longer exists"
                Return
            End If
            lines = MenuItemIngredientRepository.GetLines(item.MenuItemId)
            sold = MenuItemRepository.CountSoldInLast30Days(item.MenuItemId)
        Catch ex As Exception
            _message.ForeColor = UiTheme.Danger
            _message.Text = ex.Message
            Return
        End Try

        _selectedItem = current
        _detailTitle.Text = current.MenuItemName
        _detailName.Text = current.MenuItemName
        _detailMeta.Text = current.Category & "   ·   " & UiTheme.FormatMoney(current.SellingPrice) &
                           "   ·   " & current.Status & vbCrLf &
                           "Sold in the last 30 days: " & sold.ToString()
        _detailRule.Text = If(current.Status = "Active",
            "Available for sale in POS.",
            "Inactive: kept on past sales, hidden from POS.")

        If current.Status = "Active" Then
            _detailStatusBtn.Text = "Deactivate"
            _detailStatusBtn.BackColor = UiTheme.Danger
            _detailStatusBtn.FlatAppearance.MouseOverBackColor = Color.FromArgb(168, 32, 32)
        Else
            _detailStatusBtn.Text = "Reactivate"
            _detailStatusBtn.BackColor = UiTheme.Success
            _detailStatusBtn.FlatAppearance.MouseOverBackColor = Color.FromArgb(32, 136, 58)
        End If

        ShowDetailImage(current.ImagePath)
        _recipe.Configure(current.MenuItemId, True, lines)
        UiTheme.ApplyResponsiveScale(_split.Panel2, UiTheme.CurrentScale)
    End Sub

    Private Sub CloseDetailPane()
        _selectedItem = Nothing
        _split.Panel2Collapsed = True
    End Sub

    Private Sub ShowDetailImage(storedPath As String)
        Dim previous As Image = _detailPreview.Image
        _detailPreview.Image = Nothing
        If previous IsNot Nothing Then previous.Dispose()
        Dim fullPath As String = MenuImageStore.Resolve(storedPath)
        If fullPath = "" OrElse Not File.Exists(fullPath) Then Return
        Try
            Using stream As New FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)
                Using source As Image = Image.FromStream(stream)
                    _detailPreview.Image = New Bitmap(source)
                End Using
            End Using
        Catch
        End Try
    End Sub

    Private Sub AddItem(sender As Object, e As EventArgs)
        Dim created As New MenuItem With {.Status = "Active"}
        Dim editor As New frmMenuItemEdit(created)
        _split.Panel2Collapsed = False
        _rightCard.Visible = False
        _editorHost.Visible = True
        Dim maxDistance As Integer = _split.ClientSize.Width - _split.Panel2MinSize - _split.SplitterWidth
        If maxDistance >= _split.Panel1MinSize Then
            _split.SplitterDistance = Math.Max(_split.Panel1MinSize, Math.Min(maxDistance, _split.ClientSize.Width - 540))
        End If
        AddHandler editor.FormClosed,
            Sub()
                Dim saved As Boolean = editor.DialogResult = DialogResult.OK
                If IsDisposed OrElse _split.IsDisposed Then Return
                _editorHost.Controls.Clear()
                _editorHost.Visible = False
                _rightCard.Visible = True
                If saved Then
                    LoadCategories()
                    ReloadGrid(created.MenuItemId)
                End If
                _split.Panel2Collapsed = (_selectedItem Is Nothing)
            End Sub
        UiTheme.EmbedForm(_editorHost, editor)
    End Sub

    Private Sub EditSelectedItem(sender As Object, e As EventArgs)
        If _selectedItem Is Nothing Then Return
        Dim targetId As Integer = _selectedItem.MenuItemId
        Using editor As New frmMenuItemEdit(_selectedItem)
            If editor.ShowDialog(FindForm()) = DialogResult.OK Then
                LoadCategories()
                ReloadGrid(targetId)
            End If
        End Using
    End Sub

    Private Sub ToggleSelectedStatus(sender As Object, e As EventArgs)
        If _selectedItem Is Nothing Then Return
        Dim makeInactive As Boolean = _selectedItem.Status = "Active"
        Dim question As String
        If makeInactive Then
            question = "Deactivate " & _selectedItem.MenuItemName & "?" & vbCrLf &
                "It stays on past sales and cannot be sold while inactive."
        Else
            question = "Reactivate " & _selectedItem.MenuItemName & "?"
        End If
        If Not UiTheme.Confirm(FindForm(), question) Then
            Return
        End If

        Try
            Dim targetId As Integer = _selectedItem.MenuItemId
            MenuItemRepository.SetStatus(targetId, If(makeInactive, "Inactive", "Active"))
            ReloadGrid(targetId)
        Catch ex As Exception
            _message.ForeColor = UiTheme.Danger
            _message.Text = ex.Message
        End Try
    End Sub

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
        Dim bitmap As New Bitmap(48, 48)
        Using graphics As Graphics = Graphics.FromImage(bitmap)
            graphics.Clear(Color.FromArgb(243, 244, 246))
        End Using
        Return bitmap
    End Function

    Private Shared Function DataColumn(name As String, header As String, weight As Single) As DataGridViewTextBoxColumn
        Return New DataGridViewTextBoxColumn With {
            .Name = name,
            .HeaderText = header,
            .ReadOnly = True,
            .FillWeight = weight
        }
    End Function

End Class
