using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using MessageBox = System.Windows.MessageBox;

namespace CacheTrim;

public partial class MainWindow
{
    private void ShowPhoneBox()
    {
        BeginPage("PhoneBox", "Преврати Android-телефон в панель для компьютера. PhoneBox — отдельная сторонняя программа; её настройки открываются в браузере.");
        var cards = new WrapPanel { HorizontalAlignment = System.Windows.HorizontalAlignment.Left };
        cards.Children.Add(AdvancedModule("PHONEBOX НА КОМПЬЮТЕРЕ", "Установи официальный PhoneBox 0.9.32 или открой установленный агент. Установщик скачивается только после подтверждения, сверяется с закреплённым SHA-256 и открывается без прав администратора. Уже установленный PhoneBox может обновляться отдельно; его файл не закреплён этим хешем. Переустановка может закрыть работающий PhoneBox.",
            AdvancedButton("Установить PhoneBox", InstallPhoneBox, true),
            AdvancedButton("Запустить PhoneBox", StartPhoneBox),
            AdvancedButton("Открыть настройки PhoneBox", () => OpenSystemTool("http://127.0.0.1:8765"))));
        cards.Children.Add(AdvancedModule("ПОДКЛЮЧЕНИЕ ТЕЛЕФОНА", "1. Установи APK PhoneBox на Android со страницы автора.\n2. Запусти PhoneBox на ПК и открой его настройки.\n3. Для Wi‑Fi: General → Wi-Fi & Tailscale → включи подключение без USB, Save и Restart to apply. Нажми Pair a phone over Wi-Fi, отсканируй QR и подтверди совпадающий код. Телефон и ПК должны быть в одной сети.\n4. В Pages выбери шаблон и настрой виджеты.\n\nДля USB нужна отладка USB и доверенный кабель; её следует разрешать только доверенному компьютеру.",
            AdvancedButton("Скачать приложение на телефон", () => OpenCleanupLink("https://github.com/ersinkoc/phonebox/releases/tag/v0.9.32")),
            AdvancedButton("Инструкция автора", () => OpenCleanupLink("https://github.com/ersinkoc/phonebox/blob/v0.9.32/docs/SETUP.md"))));
        cards.Children.Add(AdvancedModule("БЕЗОПАСНОСТЬ И ОГРАНИЧЕНИЯ", "PhoneBox может управлять действиями на компьютере. Подключай только свои устройства; Wi-Fi выключен до включения в настройках PhoneBox. Сторонний Windows-установщик и агент не подписаны, Windows может их заблокировать. SHA-256 проверяет совпадение установщика, но не безопасность программы. При проблемах не отключай защиту Windows. Нужен Android 5+ и интернет для установки."));
        _pageContent!.Children.Add(cards);
    }

    private async void InstallPhoneBox()
    {
        if (_busy) { MessageBox.Show(this, "Дождись завершения текущей операции.", "PhoneBox"); return; }
        string warning = "Скачать официальный установщик PhoneBox 0.9.32 (около 50 МБ) и открыть его?\n\nУстановщик не подписан; Windows может его заблокировать. Он установит отдельную программу для текущего пользователя и может закрыть работающий PhoneBox. В мастере ты сам выберешь автозапуск. CacheTrim проверит SHA-256 и попытается открыть установщик без прав администратора; при ошибке запуск отменится. Телефонное приложение устанавливается отдельно.";
        if (MessageBox.Show(this, warning, "Установка PhoneBox", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        await RunBusyAsync("Скачиваем и проверяем установщик PhoneBox…", async () => { await PhoneBoxLauncher.StartInstallerAsync(); MessageBox.Show(this, "Мастер установки запущен. Заверши установку в его окне. Если окно не открылось, проверь сообщения Windows.", "PhoneBox", MessageBoxButton.OK, MessageBoxImage.Information); });
    }
    private void StartPhoneBox()
    {
        try { PhoneBoxLauncher.StartInstalled(); MessageBox.Show(this, "Запуск запрошен. PhoneBox работает в системном трее; затем открой его настройки.", "PhoneBox", MessageBoxButton.OK, MessageBoxImage.Information); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message + "\n\nПри необходимости запусти PhoneBox вручную из меню «Пуск» без прав администратора.", "PhoneBox", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }
}
