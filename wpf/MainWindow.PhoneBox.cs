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
            AdvancedButton("Инструкция на русском", ShowPhoneBoxGuide)));
        cards.Children.Add(AdvancedModule("БЕЗОПАСНОСТЬ И ОГРАНИЧЕНИЯ", "PhoneBox может управлять действиями на компьютере. Подключай только свои устройства; Wi-Fi выключен до включения в настройках PhoneBox. Сторонний Windows-установщик и агент не подписаны, Windows может их заблокировать. SHA-256 проверяет совпадение установщика, но не безопасность программы. При проблемах не отключай защиту Windows. Нужен Android 5+ и интернет для установки."));
        _pageContent!.Children.Add(cards);
    }

    private void ShowPhoneBoxGuide()
    {
        BeginPage("PhoneBox — инструкция", "Пошаговая инструкция для Windows и Android. PhoneBox — отдельная программа, а не встроенная функция CacheTrim. Названия пунктов в PhoneBox могут быть на английском.");
        var cards = new WrapPanel { HorizontalAlignment = System.Windows.HorizontalAlignment.Left };
        cards.Children.Add(AdvancedModule("1. УСТАНОВКА НА КОМПЬЮТЕР", "Вернись в раздел PhoneBox и нажми «Установить PhoneBox». Подтверди загрузку и дождись проверки файла. В открывшемся мастере заверши установку; автозапуск при входе в Windows выбирается там же. Затем нажми «Запустить PhoneBox» и «Открыть настройки PhoneBox».\n\nУстановщик и агент не подписаны: Windows может их заблокировать. Не отключай защиту Windows.",
            AdvancedButton("Вернуться к PhoneBox", ShowPhoneBox, true),
            AdvancedButton("Открыть настройки PhoneBox", () => OpenSystemTool("http://127.0.0.1:8765"))));
        cards.Children.Add(AdvancedModule("2. ПРИЛОЖЕНИЕ НА ТЕЛЕФОН", "Нужен Android 5 или новее; Android 6 и новее рекомендуется. Открой на телефоне страницу релиза по кнопке ниже, раскрой Assets (файлы) и скачай PhoneBox-0.9.32.apk. Открой загруженный файл и установи приложение. Android может попросить разрешить установку из выбранного источника. Скачивай APK только со страницы автора.\n\nЕсли открыл страницу на компьютере, передай APK на телефон или открой ту же страницу на телефоне. Приложение не входит в CacheTrim.",
            AdvancedButton("Страница для скачивания APK", () => OpenCleanupLink("https://github.com/ersinkoc/phonebox/releases/tag/v0.9.32"))));
        cards.Children.Add(AdvancedModule("3. ПОДКЛЮЧЕНИЕ ПО WI-FI", "Подключи телефон и компьютер к одной домашней сети. В настройках PhoneBox на ПК открой General (Общие) → Wi-Fi & Tailscale и включи Let the phone connect without the USB cable (разрешить подключение без USB). Нажми Save (Сохранить), затем Restart to apply (Перезапустить). При запросе брандмауэра разрешай доступ только для частной сети.\n\nНажми Pair a phone over Wi-Fi (Подключить телефон по Wi-Fi). В окне могут быть два QR-кода: для загрузки приложения и для подключения. Телефоном отсканируй именно код подключения, открой ссылку и выбери Open in PhoneBox. Сравни код на телефоне и ПК и подтверди только если они совпадают. Для Wi-Fi не нужны USB-отладка и кабель."));
        cards.Children.Add(AdvancedModule("4. ПОДКЛЮЧЕНИЕ ПО USB — ВМЕСТО WI-FI", "На Android открой «Настройки → О телефоне» и нажми «Номер сборки» семь раз, чтобы появились настройки разработчика. В разделе «Для разработчиков» включи «Отладка по USB». На Xiaomi, Redmi и POCO может понадобиться «Установка через USB». Названия пунктов зависят от телефона.\n\nПодключи телефон кабелем с передачей данных и подтверди отладку только для доверенного компьютера. В настройках PhoneBox открой General (Общие) → Install the phone app (Установить приложение на телефон). Для USB нужен adb; если телефон не определяется, проверь кабель и драйвер. Позже отладку и разрешения можно отключить в настройках разработчика."));
        cards.Children.Add(AdvancedModule("5. НАСТРОЙКА ПАНЕЛИ", "В настройках PhoneBox на компьютере открой Pages (Страницы), выбери готовый шаблон, добавь и расположи виджеты, затем нажми Save (Сохранить). На телефоне открой приложение PhoneBox. Для работы компьютера с телефоном агент PhoneBox должен быть запущен.\n\nЕсли настройки не открываются, сначала запусти PhoneBox. Если телефон не подключается по Wi-Fi, проверь общую сеть, включён ли Wi-Fi в PhoneBox, перезапуск после сохранения и настройки брандмауэра."));
        cards.Children.Add(AdvancedModule("БЕЗОПАСНОСТЬ", "PhoneBox может управлять компьютером. Подключай только свои доверенные устройства, не подтверждай несовпадающий код. Установка, запуск без повышенных прав и подключение телефона ещё не проверены вручную — сначала попробуй на тестовой системе."));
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
