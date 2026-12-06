# Admin window listing connection attempts
connection-log-window-title = Журнал подключений

connection-log-header-time = Время
connection-log-header-player = Игрок
connection-log-header-result = Результат
connection-log-header-server = Сервер
connection-log-header-address = Адрес

connection-log-filter-player = Игрок
connection-log-filter-refresh = Обновить
connection-log-filter-any-reason = Любой результат

connection-log-status-loading = Загрузка...
connection-log-status-count = Записей: { $count }
connection-log-status-no-pii = Адреса скрыты, для их просмотра нужен флаг PII.

connection-log-empty = Нет попыток подключения, подходящих под фильтр.
connection-log-address-hidden = скрыт

# Outcomes. These must cover every ConnectionDenyReason value.
connection-log-allowed = допущен
connection-log-denied-ban = забанен
connection-log-denied-whitelist = нет в вайтлисте
connection-log-denied-full = сервер заполнен
connection-log-denied-panic = паник-бункер
connection-log-denied-ipchecks = подозрительный адрес
connection-log-denied-nohwid = нет HWID
connection-log-denied-babyjail = детская тюрьма
