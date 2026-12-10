<div align="center">

<img src="ParkingApp/Assets/ParkingApp.png" alt="ParkingApp Extended" width="96">

# 🅿 ParkingApp Extended

### Расширенная информационная система управления автостоянкой

**Desktop parking management system · C# · WPF · SQL Server**

[![Version](https://img.shields.io/badge/Release-v4.0.1%20Extended-1764ED?style=for-the-badge)](https://github.com/Ka1asy/ParkingApp-Extended/releases/tag/v4.0.1)
![C#](https://img.shields.io/badge/C%23-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![.NET](https://img.shields.io/badge/.NET-10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)
![WPF](https://img.shields.io/badge/WPF-Windows-0078D4?style=for-the-badge)
![SQL Server](https://img.shields.io/badge/SQL%20Server-CC2927?style=for-the-badge&logo=microsoftsqlserver&logoColor=white)
![Checks](https://img.shields.io/badge/Integration%20checks-53%20passed-15803D?style=for-the-badge)

[**Возможности**](#возможности) · [**Галерея**](#галерея) · [**Запуск**](#быстрый-старт) · [**Релиз**](https://github.com/Ka1asy/ParkingApp-Extended/releases/tag/v4.0.1)

</div>

---

## О проекте

**ParkingApp Extended** — настольное Windows-приложение для автоматизации работы автостоянки: от бронирования места и регистрации автомобиля до оформления оплаты, анализа выручки и администрирования сотрудников.

Обновление **v4.0.1** добавляет фирменную иконку Windows и отдельное группирование приложения на панели задач.

Проект вырос из учебной информационной системы в самостоятельную расширенную редакцию, в которой реализованы практические сценарии работы администратора, оператора и гостя. Интерфейс выполнен в компактной мобильной стилистике с поддержкой светлой и тёмной тем.

<table>
  <tr>
    <td align="center" width="33%"><a href="docs/screenshots/map-dark.png"><img src="docs/screenshots/map-dark.png" alt="Интерактивная карта парковки в тёмной теме" width="250"></a><br><b>Карта парковки</b></td>
    <td align="center" width="33%"><a href="docs/screenshots/admin-dashboard.png"><img src="docs/screenshots/admin-dashboard.png" alt="Панель администратора" width="250"></a><br><b>Панель управления</b></td>
    <td align="center" width="33%"><a href="docs/screenshots/analytics.png"><img src="docs/screenshots/analytics.png" alt="Финансовые отчёты и графики" width="250"></a><br><b>Финансовая аналитика</b></td>
  </tr>
</table>

## Возможности

| Модуль | Функционал |
| :--- | :--- |
| 🗺️ **Парковка** | Интерактивная карта по зонам, свободные, занятые и забронированные места; фильтры и списочный режим |
| 📋 **Бронирование** | Заявки гостей, подтверждение и отклонение оператором |
| 🚗 **Учёт** | Клиенты, автомобили, тарифы, скидки и поиск по справочникам |
| ⏱️ **Парковочные сессии** | Регистрация заезда и выезда, таймер и текущая расчётная стоимость стоянки |
| 💳 **Оплата** | Расчёт по тарифу, фиксация платежа, история и электронная нефискальная квитанция с печатью в том числе через PDF-принтер |
| 📊 **Аналитика** | Выручка, заезды и оплаты за 14 дней, 12 месяцев или 5 лет; экспорт в Excel `.xlsx` |
| 🔐 **Аккаунты** | Регистрация гостей, выдача операторских аккаунтов, блокировка, сброс и восстановление паролей |
| 🧾 **Аудит** | Журнал операций с датой, сотрудником, действием и деталями |
| 💾 **Данные** | Резервное копирование SQL Server и восстановление в отдельную базу без перезаписи рабочей |
| 🌙 **Интерфейс** | Светлая и тёмная темы, скруглённые карточки, единый стиль модальных окон |

### Роли пользователей

| Гость | Оператор | Администратор |
| :--- | :--- | :--- |
| Просмотр парковки | Обработка заявок | Все функции оператора |
| Поиск свободного места | Учёт клиентов и авто | Управление местами и тарифами |
| Отправка заявки | Заезд, выезд и оплата | Создание и блокировка операторов |
| Регистрация и восстановление | Просмотр и печать квитанций | Аналитика, аудит, резервные копии |

## Галерея

<table>
  <tr>
    <th>Авторизация и регистрация</th>
    <th>Активные парковочные сессии</th>
  </tr>
  <tr>
    <td align="center"><a href="docs/screenshots/login.png"><img src="docs/screenshots/login.png" alt="Форма входа и регистрации" width="300"></a></td>
    <td align="center"><a href="docs/screenshots/sessions.png"><img src="docs/screenshots/sessions.png" alt="Оформление заезда, таймер и текущая стоимость" width="300"></a></td>
  </tr>
  <tr>
    <th>Светлая тема и парковочные места</th>
    <th>Тёмная тема и панель администратора</th>
  </tr>
  <tr>
    <td align="center"><a href="docs/screenshots/map-light.png"><img src="docs/screenshots/map-light.png" alt="Парковочные места в светлой теме" width="300"></a></td>
    <td align="center"><a href="docs/screenshots/admin-dark.png"><img src="docs/screenshots/admin-dark.png" alt="Панель управления в тёмной теме" width="300"></a></td>
  </tr>
  <tr>
    <th>Заявки на бронирование</th>
    <th>Справочник клиентов</th>
  </tr>
  <tr>
    <td align="center"><a href="docs/screenshots/requests.png"><img src="docs/screenshots/requests.png" alt="Заявка со статусом ожидания" width="300"></a></td>
    <td align="center"><a href="docs/screenshots/clients.png"><img src="docs/screenshots/clients.png" alt="Справочник с поиском и редактированием записей" width="300"></a></td>
  </tr>
  <tr>
    <th>Журнал операций</th>
    <th>Электронная квитанция</th>
  </tr>
  <tr>
    <td align="center"><a href="docs/screenshots/audit.png"><img src="docs/screenshots/audit.png" alt="Журнал действий" width="300"></a></td>
    <td align="center" valign="top"><a href="docs/screenshots/receipt.png"><img src="docs/screenshots/receipt.png" alt="Квитанция об оплате" width="300"></a></td>
  </tr>
</table>

> Все скриншоты сделаны в настоящем приложении из отдельной тестовой базы. Имена, номера автомобилей, телефоны и статистические показатели на них вымышлены. Рабочая база и действующие учётные данные не входят в репозиторий.

## Технологии

- **C# / .NET 10** — логика, валидация данных и расчёт стоимости стоянки.
- **WPF / XAML** — пользовательский интерфейс, стили, темы и модальные окна.
- **Microsoft SQL Server LocalDB / Express** — реляционная база данных, связи и транзакции.
- **Microsoft.Data.SqlClient** — параметризованные SQL-запросы.
- **Open XML** — генерация файлов Excel без обязательной установки Microsoft Excel.
- **PBKDF2-SHA256** — хеширование паролей и секретных кодов восстановления.

### Структура проекта

```text
ParkingApp-Extended/
├── ParkingApp/              # WPF-приложение
├── ParkingApp.Checks/       # Автоматические и интеграционные проверки
├── docs/screenshots/        # Галерея интерфейса
├── Database.sql             # Схема новой базы и исходные справочники
├── Migration_Extended.sql    # Безопасное обновление существующей базы
└── ParkingApp.slnx          # Решение Visual Studio
```

## Быстрый старт

### Требования

- Windows, Visual Studio с компонентом **«Разработка классических приложений .NET»**.
- .NET 10 SDK.
- SQL Server Express LocalDB либо совместимый экземпляр SQL Server.

### Установка и запуск

```powershell
git clone https://github.com/Ka1asy/ParkingApp-Extended.git
cd ParkingApp-Extended
```

1. Создайте пустую базу `ParkingDB` в SQL Server. Выполните в ней `Database.sql`. Скрипт предназначен только для новой пустой базы.
2. Если база уже существует и содержит схему ParkingApp, выполните `Migration_Extended.sql` вместо повторного создания таблиц. Миграция сохраняет имеющиеся записи.
3. Создайте первоначальный аккаунт администратора в таблице `Users` (роль `RoleId = 1`) с уникальным временным паролем. При первом входе приложение заменит первоначальный пароль хешем PBKDF2. Операторы создаются администратором, гости могут регистрироваться самостоятельно. Не публикуйте пароль и сохраните полученный при первом входе код восстановления.
4. Откройте `ParkingApp.slnx` в Visual Studio и запустите проект **ParkingApp** либо используйте команды:

```powershell
dotnet build ParkingApp.slnx
dotnet run --project ParkingApp
```

По умолчанию приложение подключается к `(localdb)\MSSQLLocalDB`, базе `ParkingDB`, используя Windows-аутентификацию. Для подключения к другому экземпляру укажите строку подключения в переменной окружения `PARKINGAPP_CONNECTION`.

<details>
<summary><b>Подробнее о расчёте стоимости и восстановлении базы</b></summary>

До окончания льготного периода стоимость стоянки равна нулю. Затем полные сутки оплачиваются по меньшей из суточной ставки и стоимости 24 часов; остаток округляется до часа и ограничивается суточной ставкой. Итог уменьшается на скидку.

Резервные копии создаются в формате `.bak`. Восстановление выполняется в отдельную базу, которую можно открыть в приложении, сохранив исходную `ParkingDB`. Файлы копий содержат данные пользователей — храните их вне репозитория.

Секретный код восстановления выдаётся при создании учётной записи или первом входе существующего пользователя. При использовании или перевыпуске прежний код становится недействительным.

</details>

## Проверка качества

Версия `v4.0` собрана без ошибок и предупреждений. Пройдены **53 основные проверки**, включая расчёт тарифа, бронирование, контроль прав, восстановление пароля, блокировку аккаунта, журнал, Excel, квитанции и резервные копии. Отдельно проверено восстановление копии предыдущей редакции.

```powershell
dotnet run --project ParkingApp.Checks
```

Для интеграционных проверок используется отдельная пустая база с именем, начинающимся на `ParkingApp_Check_`. После применения `Database.sql` настройте на неё `PARKINGAPP_CONNECTION` и запустите:

```powershell
dotnet run --project ParkingApp.Checks -- integration
```

Проверки запрещают использование рабочей базы. Для создания UI-снимков предусмотрен второй аргумент с локальной папкой вывода.

---

<div align="center">



**ParkingApp Extended · v4.0.1**<br>
Автор репозитория: [Ka1asy](https://github.com/Ka1asy)

[Посмотреть исходный код](https://github.com/Ka1asy/ParkingApp-Extended) · [Открыть релиз v4.0.1](https://github.com/Ka1asy/ParkingApp-Extended/releases/tag/v4.0.1)

</div>
