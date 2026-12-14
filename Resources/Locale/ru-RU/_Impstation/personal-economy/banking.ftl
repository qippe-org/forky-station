# bank card stuff
bank-card-name = Банковская карта {$name}
bank-card-description = Эта банковская карта принадлежит {$name}.
bank-card-slot-name = Банковская карта
bank-card-examine-account-number = Номер счёта: {$number}

# character info menu
bank-character-heading = Банковский счёт
bank-character-account = Номер счёта: # {$number}
bank-character-pin = PIN-код: {$pin}

# atm stuff
atm-machine-window-title = Банкомат
atm-machine-no-transactions = По данному счёту не было совершено никаких операций
atm-invalid-account-number = Пожалуйста, вставьте банковскую карту, чтобы продолжить
atm-card-unprogrammed = Эта карта не запрограммирована.
atm-insert-card-button = Вставить карту
atm-eject-card-button = Извлечь карту
atm-deposit-button = Внести
atm-withdraw-button = Снять
atm-withdraw-amount-placeholder = Сумма
atm-pin-entry-title = Введите ПИН-код
atm-pin-entry-prompt = Введите 4-значный ПИН-код, чтобы продолжить.

# NanoBank branded stuff
nanobank-title = NanoBank
nanobank-tagline = Единственный банк, который вам понадобится.
nanobank-welcome = Добро пожаловать, {$name}!
nanobank-balance-label = Баланс
nanobank-balance-amount = N$ {$balance}
nanobank-recent-transactions = Последние транзакции
nanobank-next-payday-label = Следующая зарплата
nanobank-next-payday = N$ {$amount} через {$time}
nanobank-next-payday-suspended = Выплаты приостановлены
nanobank-transaction-amount-in = +N$ {$amount}
nanobank-transaction-amount-out = -N$ {$amount}
nanobank-transaction-counterparty = {$name} #{$number}
nanobank-category-purchase = Покупка
nanobank-category-deposit = Вклад
nanobank-transaction-tooltip-in = Вы получили N$ {$amount} от {$name} (#{$number}) по причине «{$reason}»
nanobank-transaction-tooltip-out = Вы отправили N$ {$amount} {$name} (#{$number}) по причине «{$reason}»

transfer-funds-button-title = Перевести средства

# transaction window
transaction-window-title = Перевод средств
atm-recipient-transfer-number = Получатель:
atm-transfer-amount = Сумма:
atm-transfer-reason = Причина:
atm-transfer-reason-charcount = Осталось {$count} символов
transaction-low-funds = Ошибка: недостаточно средств
transaction-no-recipient = Ошибка: получатель не существует
atm-cancel-button-label = Отменить
atm-confirm-button-label = Подтвердить
atm-really-confirm-label = Действительно подтвердить

# pos system
pos-window-title = Система торговой точки
pos-begin-setup-text = Это устройство ещё не настроено. Нажмите кнопку ниже, чтобы начать
pos-begin-setup-present-card = Это устройство ещё не настроено. Введите действительный номер счёта или предъявите действительную банковскую карту, чтобы продолжить
pos-begin-setup-button-text = Начать настройку
pos-setup-title = Настройка торговой точки
pos-setup-merchant-name = Название торговой точки
pos-setup-merchant-name-placeholder = например, Fête de la Vanille
pos-setup-recipient-account-number = Номер счёта получателя
pos-setup-charge-amount = Сумма списания
pos-setup-reason = Причина
pos-setup-err-invalid-recipient = Ошибка: недопустимый получатель
pos-setup-err-invalid-transfer-amount = Ошибка: пожалуйста, укажите сумму списания
pos-setup-confirmed = Настройки обновлены!
pos-clear-setup-button-label = Очистить настройки
pos-confirm-setup-button-label = Подтвердить

pos-payment-present-card = Предъявите банковскую карту для оплаты
pos-merchant-button = Настройки продавца

# merchant lock
pos-lock-title = Вход для продавца
pos-lock-prompt = Введите банковский PIN-код на клавиатуре, чтобы получить доступ к настройкам продавца
pos-lock-present-card = Приложите банковскую карту, чтобы активировать этот терминал
pos-lock-invalid = Неверный PIN-код
pos-payment-review-title = Проверка покупки
pos-payment-name-and-number = {$name} (#{$number})
pos-payment-is-trying-to-charge = Происходит попытка списания средств
pos-payment-scrip-amount = N${$amount}
pos-payment-subtotal = Промежуточная сумма
pos-payment-tax-label = Налог ({$percent}%)
pos-payment-total = Итого
pos-payment-reason = за «{$reason}»
pos-payment-confirm-button-label = Подтвердить транзакцию
pos-payment-cancel-button-label = Отменить
pos-tax-reason = Налог с продаж
pos-station-linked = Этот терминал теперь управляется NanoTrasen.
pos-station-link-failed = Сбой при подключении! Не найден банковский счёт для привязки к этому терминалу.
pos-tip-reason = Чаевые

# tip menu
pos-tip-window-title = Добавить чаевые?
pos-tip-select = Выбрать размер чаевых
pos-tip-preview = N${$amount}
pos-tip-15 = 15% — Хорошо!
pos-tip-18 = 18% — Отлично!
pos-tip-20 = 20% — Вау!
pos-tip-25 = 25% — Лучшее обслуживание!
pos-tip-custom = Своя сумма
pos-tip-custom-confirm = Чаевые
pos-tip-none = Без чаевых
pos-tip-pretax = Чаевые рассчитываются до уплаты налога

# account management console
account-management-window-title = Система учёта платежей
account-management-access-denied = Доступ запрещен.
nanobank-station-balance = Баланс станции
nanobank-next-cycle = Следующий цикл
nanobank-account-records = Данные по счетам
nanobank-search-placeholder = Поиск по имени или номеру...
nanobank-tab-accounts = Счета
nanobank-tab-departments = Отделы
nanobank-suspend-dept-button = Приостановить
nanobank-resume-dept-button = Возобновить
nanobank-status-label = Статус
nanobank-status-eligible = Имеет право
nanobank-status-suspended = Приостановлено
nanobank-set-suspended-button = Приостановить выплаты
nanobank-set-eligible-button = Возобновить выплаты
nanobank-reason-placeholder = Причина
nanobank-current-pay-label = Текущая выплата
nanobank-pay-per-cycle = {$amount} Cкр/цикл
nanobank-set-pay-button = Установить новую выплату
nanobank-grant-bonus-label = Назначить бонус
nanobank-grant-bonus-button = Назначить бонус
nanobank-input-placeholder = ввод
nanobank-unknown-account = Неизвестно
nanobank-placeholder = ---
nanobank-station-bank = Банк станции
nanobank-bonus-reason = Бонус
nanobank-cash = Наличные
nanobank-deposit-reason = Вклад
nanobank-withdrawal-reason = Снятие средств
nanobank-exchange-tax-name = Налог на обмен валюты
nanobank-exchange-tax-reason = Налог на обмен валюты
nanobank-scrip-cashout-reason = Обналичено
nanobank-salary-reason = Заработная плата
nanobank-withheld = Удержано
nanobank-withheld-reason = Удержано: {$reason}
nanobank-withheld-wanted = Разыскивается
nanobank-withheld-detained = Задержано

# currency exchange
currency-exchange-window-title = Обмен валюты
currency-exchange-slot-name = Наличные
currency-exchange-title = Спесо {"<->"} Скрип
currency-exchange-rate = Налог на конвертацию: {$tax}%
currency-exchange-empty = Введите спесо или скрип, чтобы начать.
currency-exchange-inserted = Введено: {$count} {$currency}
currency-exchange-preview = Вы получите: {$amount} {$currency}
currency-exchange-spesos = спесо
currency-exchange-scrip = скрипов
currency-exchange-insert-button = Вставить наличные
currency-exchange-eject-button = Извлечь
currency-exchange-convert-button = Конвертировать

# card programming
nanobank-program-card-button = Программировать карту
nanobank-program-card-title = Программирование банковской карты
nanobank-back-button = Назад
nanobank-write-card-button = Записать данные счета на карту
nanobank-card-target = Запись: {$name}
nanobank-no-account-selected = счёт не выбран
nanobank-card-slot-empty = Карта не вставлена
nanobank-card-slot-filled = Карта вставлена

# new business account
nanobank-new-account-title = Новый бизнес-счёт
nanobank-new-account-subtext = Создайте бизнес-счёт для начинающего предпринимателя.
nanobank-new-account-placeholder = Название компании
nanobank-new-account-button = Создать счёт

# scrip cash-out
nanobank-cash-out-button = Кэш-аут
nanobank-cash-out-title = Станция кэш-аута скрипов
nanobank-cash-out-balance = Станционные скрипы: {$balance}
nanobank-cash-out-rate = Ставка: {$rate} скрипов за спесо
nanobank-cash-out-confirm = Конвертировать
nanobank-cash-out-preview = Станция получает: {$amount} спесо

materials-scrip = скрип
stack-scrip = скрип
