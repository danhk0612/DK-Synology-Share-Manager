using System.Windows;
using System.Windows.Controls;
using SynologyShareManager.Models;
using SynologyShareManager.Services;

namespace SynologyShareManager.Views;

public partial class LinkEditorWindow : Window
{
    private readonly DsmApiClient _client;
    private readonly SharingLink? _original;
    private string? _createdId;
    public bool LinkCreated => _createdId is not null;
    public LinkEditorWindow(DsmApiClient client, SharingLink? original = null)
    {
        InitializeComponent();
        _client = client; _original = original;
        AvailablePicker.SelectedDate = DateTime.Today;
        ExpirePicker.SelectedDate = DateTime.Today.AddDays(7);
        if (original != null)
        {
            Title = "DK Synology Share Manager — 공유 링크 수정";
            HeaderText.Text = $"공유 링크 수정 — {original.Owner}";
            PathInput.Text = original.Path;
            BrowseButton.IsEnabled = false;
            AvailablePicker.SelectedDate = SharingLink.DatePart(original.AvailableRaw) ?? DateTime.Today;
            ExpirePicker.SelectedDate = SharingLink.DatePart(original.ExpiredRaw) ?? DateTime.Today.AddDays(7);
            AvailableCheck.IsChecked = !SharingLink.IsUnset(original.AvailableRaw);
            ExpireCheck.IsChecked = !SharingLink.IsUnset(original.ExpiredRaw);
            (PasswordMode.Items[0] as ComboBoxItem)!.Content = "기존 비밀번호 유지";
            PasswordMode.SelectedIndex = 0;
        }
        else
        {
            (PasswordMode.Items[2] as ComboBoxItem)!.IsEnabled = false;
            PasswordHint.Text = "암호 없음이 기본값입니다.";
        }
    }
    private void DateCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (AvailablePicker == null || ExpirePicker == null) return;
        AvailablePicker.IsEnabled = AvailableCheck.IsChecked == true;
        ExpirePicker.IsEnabled = ExpireCheck.IsChecked == true;
    }
    private void PasswordMode_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (PasswordInput != null) PasswordInput.IsEnabled = PasswordMode.SelectedIndex == 1;
    }
    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FilePickerWindow(_client) { Owner = this };
        if (picker.ShowDialog() == true) PathInput.Text = picker.SelectedPath;
    }
    private async void Save_Click(object sender, RoutedEventArgs e)
    {
        if (_original == null && string.IsNullOrWhiteSpace(PathInput.Text))
        {
            MessageBox.Show("NAS에서 공유할 파일 또는 폴더를 선택하세요."); return;
        }
        DateTime? available = AvailableCheck.IsChecked == true ? AvailablePicker.SelectedDate : null;
        DateTime? expires = ExpireCheck.IsChecked == true ? ExpirePicker.SelectedDate : null;
        if ((AvailableCheck.IsChecked == true && !available.HasValue) || (ExpireCheck.IsChecked == true && !expires.HasValue))
        {
            MessageBox.Show("지정한 날짜를 선택하세요."); return;
        }
        if (available.HasValue && expires.HasValue && available.Value.Date > expires.Value.Date)
        {
            MessageBox.Show("만료일은 시작일보다 빠를 수 없습니다."); return;
        }
        PasswordAction action = PasswordMode.SelectedIndex switch
        {
            1 => PasswordAction.Change,
            2 => PasswordAction.Remove,
            _ => PasswordAction.Keep
        };
        if (action == PasswordAction.Change && (PasswordInput.Password.Length is < 1 or > 16))
        {
            MessageBox.Show("비밀번호는 1~16자로 입력하세요."); return;
        }
        SaveButton.IsEnabled = false;
        CancelButton.IsEnabled = false;
        EditorFields.IsEnabled = false;
        try
        {
            SharingLink result;
            if (_original == null)
            {
                _createdId ??= await _client.CreateLinkAsync(PathInput.Text,
                    action == PasswordAction.Change ? PasswordInput.Password : null, available, expires);
                result = await _client.GetLinkAsync(_createdId);
                if (result.Id != _createdId || string.IsNullOrWhiteSpace(result.Url))
                    throw new InvalidOperationException("생성된 링크의 ID 또는 URL을 확인할 수 없습니다.");
            }
            else
                result = await _client.EditLinkAsync(_original, action, PasswordInput.Password, available, expires);
            if (_original == null)
                MessageBox.Show("공유 링크를 생성했습니다.\n\n" + result.Url, "완료");
            DialogResult = true;
        }
        catch (Exception ex) when (LinkCreated)
        {
            HeaderText.Text = "링크 생성 완료 · 상세 조회 필요";
            SaveButton.Content = "상세 조회 재시도";
            CancelButton.Content = "닫기";
            MessageBox.Show("공유 링크는 이미 생성됐습니다. 상세 조회를 다시 시도하거나 창을 닫아 목록을 확인하세요.\n\n" + ex.Message,
                "공유 링크 상세 조회 실패", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "공유 링크 저장 실패", MessageBoxButton.OK, MessageBoxImage.Error); }
        finally
        {
            SaveButton.IsEnabled = true;
            CancelButton.IsEnabled = true;
            EditorFields.IsEnabled = !LinkCreated;
        }
    }
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (!SaveButton.IsEnabled && DialogResult != true) e.Cancel = true;
        base.OnClosing(e);
    }
    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
