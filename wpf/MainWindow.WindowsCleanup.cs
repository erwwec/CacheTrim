using System;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;

namespace CacheTrim;

public partial class MainWindow
{
    private void OpenCleanupLink(string url)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { System.Windows.MessageBox.Show(this, ex.Message, "Не удалось открыть страницу GitHub", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private async void LaunchExternalWindowsTool(ExternalWindowsTools.Tool tool)
    {
        if (_busy) { System.Windows.MessageBox.Show(this, "Дождись завершения текущей операции.", "CacheTrim"); return; }
        var info = ExternalWindowsTools.Get(tool);
        string extra = tool == ExternalWindowsTools.Tool.Tiny11Builder
            ? "\n\nTiny11 Builder создаёт установочный образ, а не очищает текущую Windows. Режим Core удаляет обновления и защиту. Сначала проверяй образ в виртуальной машине. Пакет не подписан."
            : "\n\nИнструмент может удалять приложения и менять настройки и защиту Windows. Изучи варианты и создай резервную копию и точку восстановления. Не все изменения можно точно откатить.";
        string warning = "Открыть " + info.Name + "?\n\nCacheTrim скачает закреплённый официальный пакет с GitHub, проверит SHA-256 и запустит сторонний инструмент с правами администратора. Сумма подтверждает только целостность, а не безопасность. Инструмент может использовать интернет и вносить опасные изменения после твоего выбора.\n\n" +
            (tool == ExternalWindowsTools.Tool.Tiny11Builder ? "Tiny11 Builder скачивается отдельно у автора и не входит в CacheTrim. Для него нужно около 100 МБ загрузки и место для распаковки." : "Для работы нужен интернет. Перед запуском изучи инструкции автора.") + extra;
        if (System.Windows.MessageBox.Show(this, warning, "Сторонний инструмент", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        await RunBusyAsync("Скачиваем и проверяем " + info.Name + "…", async () => await Task.Run(() => ExternalWindowsTools.LaunchAsync(tool)));
    }

    private void ShowWindowsCleanup()
    {
        BeginPage("Очистка Windows", "Сторонние программы открываются отдельно. Выбери инструмент и подтверди загрузку и запуск; CacheTrim не применяет действия автоматически.");
        WrapPanel tools = new() { HorizontalAlignment = System.Windows.HorizontalAlignment.Left };
        tools.Children.Add(AdvancedModule("WIN11DEBLOAT", "Удаление предустановленных приложений и настройка функций Windows. Инструмент может менять систему и профиль пользователя.",
            AdvancedButton("Открыть Win11Debloat", () => LaunchExternalWindowsTool(ExternalWindowsTools.Tool.Win11Debloat), true),
            AdvancedButton("Официальный репозиторий", () => OpenCleanupLink("https://github.com/Raphire/Win11Debloat"))));
        tools.Children.Add(AdvancedModule("WINUTIL", "Установка программ, обслуживание и настройки Windows. Действия могут влиять на всю систему.",
            AdvancedButton("Открыть WinUtil", () => LaunchExternalWindowsTool(ExternalWindowsTools.Tool.WinUtil), true),
            AdvancedButton("Официальный репозиторий", () => OpenCleanupLink("https://github.com/ChrisTitusTech/winutil"))));
        tools.Children.Add(AdvancedModule("TINY11 BUILDER — СОЗДАНИЕ ОБРАЗА WINDOWS", "Создаёт установочный образ Windows 11. Это не очистка установленной системы. У инструмента нет заявленной лицензии на распространение, поэтому пакет скачивается отдельно от автора.",
            AdvancedButton("Открыть Tiny11 Builder", () => LaunchExternalWindowsTool(ExternalWindowsTools.Tool.Tiny11Builder), true),
            AdvancedButton("Официальный репозиторий", () => OpenCleanupLink("https://github.com/ntdevlabs/tiny11builder"))));
        _pageContent!.Children.Add(tools);
    }
}
