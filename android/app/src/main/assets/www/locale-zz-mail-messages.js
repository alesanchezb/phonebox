'use strict';
// PhoneBox interface translations for the messages of the Mail widget (its list, opening one, marking one as read), the
// filters of a mail account and the "new mail arrives" rule (docs/MAIL.md). The counts' texts are in locale-zz-mail.js.
// Loads after locale-zz-night.js and uses its deep merge (check-release.py parses the literal below).
window.PhoneBoxLocaleData = Object.assign(pbNightMerge(window.PhoneBoxLocaleData || {}, {
  "en": {
    "strings": {
      "w.mail.nothing": "No unread mail",
      "w.mail.noSubject": "(no subject)",
      "w.mail.markRead": "Mark as read: {subject}",
      "w.mail.undo": "Undo",
      "w.mail.readFailed": "Could not mark it as read",
      "s.mail.days": "Only the last … days (0 = all)",
      "s.mail.primary": "Only the Primary tab (Gmail)",
      "s.r.sn.c.mail-new": "new mail arrives",
      "s.r.mailMatch": "any account or sender (or: work|ana@example.com)",
      "s.r.mailHint": "In the text, {from} and {subject} are the new messages' sender and subject; they are sent to the phone."
    }
  },
  "tr": {
    "strings": {
      "w.mail.nothing": "Okunmamış posta yok",
      "w.mail.noSubject": "(konu yok)",
      "w.mail.markRead": "Okundu olarak işaretle: {subject}",
      "w.mail.undo": "Geri al",
      "w.mail.readFailed": "Okundu olarak işaretlenemedi",
      "s.mail.days": "Yalnızca son … gün (0 = tümü)",
      "s.mail.primary": "Yalnızca Birincil sekmesi (Gmail)",
      "s.r.sn.c.mail-new": "yeni posta geliyor",
      "s.r.mailMatch": "herhangi bir hesap veya gönderen (veya: is|ana@example.com)",
      "s.r.mailHint": "Metinde {from} ve {subject}, yeni iletilerin göndereni ve konusudur; telefona gönderilir."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "IMAP hesaplarınızdaki okunmamış postalar: her hesap ve klasör için bir sayı ve açarsanız en yeni iletiler; bunları açabilir veya okundu olarak işaretleyebilirsiniz (hesapları Ayarlar › Genel › Posta bölümünden kurun, bkz. docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "En yeni okunmamış iletileri listele (gönderen ve konu telefona gider)",
      "Tap a message to open it in the computer's browser (Gmail)": "Bir iletiyi bilgisayarın tarayıcısında açmak için dokun (Gmail)",
      "Button that marks a message as read": "İletiyi okundu olarak işaretleyen düğme",
      "📬 New mail → notification": "📬 Yeni posta → bildirim"
    }
  },
  "de": {
    "strings": {
      "w.mail.nothing": "Keine ungelesenen E-Mails",
      "w.mail.noSubject": "(kein Betreff)",
      "w.mail.markRead": "Als gelesen markieren: {subject}",
      "w.mail.undo": "Rückgängig",
      "w.mail.readFailed": "Konnte nicht als gelesen markiert werden",
      "s.mail.days": "Nur die letzten … Tage (0 = alle)",
      "s.mail.primary": "Nur der Tab „Allgemein“ (Gmail)",
      "s.r.sn.c.mail-new": "neue E-Mails eintreffen",
      "s.r.mailMatch": "jedes Konto oder jeder Absender (oder: arbeit|ana@example.com)",
      "s.r.mailHint": "Im Text stehen {from} und {subject} für Absender und Betreff der neuen Nachrichten; sie werden ans Telefon gesendet."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "Ungelesene E-Mails deiner IMAP-Konten: eine Zahl je Konto und Ordner und auf Wunsch die neuesten Nachrichten, zum Öffnen oder Als-gelesen-Markieren (Konten unter Einstellungen › Allgemein › E-Mail einrichten, siehe docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "Die neuesten ungelesenen Nachrichten auflisten (das Telefon erhält Absender und Betreff)",
      "Tap a message to open it in the computer's browser (Gmail)": "Nachricht antippen, um sie im Browser des Computers zu öffnen (Gmail)",
      "Button that marks a message as read": "Schaltfläche, die eine Nachricht als gelesen markiert",
      "📬 New mail → notification": "📬 Neue E-Mail → Benachrichtigung"
    }
  },
  "fr": {
    "strings": {
      "w.mail.nothing": "Aucun courriel non lu",
      "w.mail.noSubject": "(sans objet)",
      "w.mail.markRead": "Marquer comme lu : {subject}",
      "w.mail.undo": "Annuler",
      "w.mail.readFailed": "Impossible de le marquer comme lu",
      "s.mail.days": "Seulement les … derniers jours (0 = tous)",
      "s.mail.primary": "Seulement l'onglet Principale (Gmail)",
      "s.r.sn.c.mail-new": "un nouveau courriel arrive",
      "s.r.mailMatch": "n'importe quel compte ou expéditeur (ou : travail|ana@example.com)",
      "s.r.mailHint": "Dans le texte, {from} et {subject} sont l'expéditeur et l'objet des nouveaux messages ; ils sont envoyés au téléphone."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "Courriels non lus de vos comptes IMAP : un nombre par compte et par dossier et, si vous l'activez, les messages les plus récents, à ouvrir ou à marquer comme lus (configurez les comptes dans Paramètres › Général › Courriel, voir docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "Lister les messages non lus les plus récents (le téléphone reçoit leur expéditeur et leur objet)",
      "Tap a message to open it in the computer's browser (Gmail)": "Toucher un message pour l'ouvrir dans le navigateur de l'ordinateur (Gmail)",
      "Button that marks a message as read": "Bouton qui marque un message comme lu",
      "📬 New mail → notification": "📬 Nouveau courriel → notification"
    }
  },
  "es": {
    "strings": {
      "w.mail.nothing": "No hay correo sin leer",
      "w.mail.noSubject": "(sin asunto)",
      "w.mail.markRead": "Marcar como leído: {subject}",
      "w.mail.undo": "Deshacer",
      "w.mail.readFailed": "No se pudo marcar como leído",
      "s.mail.days": "Solo los últimos … días (0 = todos)",
      "s.mail.primary": "Solo la pestaña Principal (Gmail)",
      "s.r.sn.c.mail-new": "llega correo nuevo",
      "s.r.mailMatch": "cualquier cuenta o remitente (o: trabajo|ana@example.com)",
      "s.r.mailHint": "En el texto, {from} y {subject} son el remitente y el asunto de los mensajes nuevos; se envían al teléfono."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "Correo sin leer en tus cuentas IMAP: un conteo por cuenta y carpeta y, si lo activas, los mensajes más recientes, para abrirlos o marcarlos como leídos (configura las cuentas en Ajustes › General › Correo, ver docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "Listar los mensajes sin leer más recientes (el teléfono recibe el remitente y el asunto)",
      "Tap a message to open it in the computer's browser (Gmail)": "Tocar un mensaje para abrirlo en el navegador del ordenador (Gmail)",
      "Button that marks a message as read": "Botón que marca un mensaje como leído",
      "📬 New mail → notification": "📬 Correo nuevo → notificación"
    }
  },
  "it": {
    "strings": {
      "w.mail.nothing": "Nessuna posta non letta",
      "w.mail.noSubject": "(nessun oggetto)",
      "w.mail.markRead": "Segna come letto: {subject}",
      "w.mail.undo": "Annulla",
      "w.mail.readFailed": "Impossibile segnarlo come letto",
      "s.mail.days": "Solo gli ultimi … giorni (0 = tutti)",
      "s.mail.primary": "Solo la scheda Principale (Gmail)",
      "s.r.sn.c.mail-new": "arriva nuova posta",
      "s.r.mailMatch": "qualsiasi account o mittente (o: lavoro|ana@example.com)",
      "s.r.mailHint": "Nel testo, {from} e {subject} sono il mittente e l'oggetto dei nuovi messaggi; vengono inviati al telefono."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "Posta non letta nei tuoi account IMAP: un conteggio per account e cartella e, se lo attivi, i messaggi più recenti, da aprire o segnare come letti (configura gli account in Impostazioni › Generali › Posta, vedi docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "Elenca i messaggi non letti più recenti (il telefono riceve mittente e oggetto)",
      "Tap a message to open it in the computer's browser (Gmail)": "Tocca un messaggio per aprirlo nel browser del computer (Gmail)",
      "Button that marks a message as read": "Pulsante che segna un messaggio come letto",
      "📬 New mail → notification": "📬 Nuova posta → notifica"
    }
  },
  "pt": {
    "strings": {
      "w.mail.nothing": "Não há correio por ler",
      "w.mail.noSubject": "(sem assunto)",
      "w.mail.markRead": "Marcar como lida: {subject}",
      "w.mail.undo": "Anular",
      "w.mail.readFailed": "Não foi possível marcar como lida",
      "s.mail.days": "Só os últimos … dias (0 = todos)",
      "s.mail.primary": "Só o separador Principal (Gmail)",
      "s.r.sn.c.mail-new": "chega correio novo",
      "s.r.mailMatch": "qualquer conta ou remetente (ou: trabalho|ana@example.com)",
      "s.r.mailHint": "No texto, {from} e {subject} são o remetente e o assunto das novas mensagens; são enviados para o telefone."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "Correio não lido nas suas contas IMAP: uma contagem por conta e pasta e, se o ativar, as mensagens mais recentes, para abrir ou marcar como lidas (configure as contas em Definições › Geral › Correio, ver docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "Listar as mensagens não lidas mais recentes (o telefone recebe o remetente e o assunto)",
      "Tap a message to open it in the computer's browser (Gmail)": "Tocar numa mensagem para a abrir no navegador do computador (Gmail)",
      "Button that marks a message as read": "Botão que marca uma mensagem como lida",
      "📬 New mail → notification": "📬 Correio novo → notificação"
    }
  },
  "pt-BR": {
    "strings": {
      "w.mail.nothing": "Nenhum e-mail não lido",
      "w.mail.noSubject": "(sem assunto)",
      "w.mail.markRead": "Marcar como lido: {subject}",
      "w.mail.undo": "Desfazer",
      "w.mail.readFailed": "Não foi possível marcar como lido",
      "s.mail.days": "Só os últimos … dias (0 = todos)",
      "s.mail.primary": "Só a guia Principal (Gmail)",
      "s.r.sn.c.mail-new": "chega um novo e-mail",
      "s.r.mailMatch": "qualquer conta ou remetente (ou: trabalho|ana@example.com)",
      "s.r.mailHint": "No texto, {from} e {subject} são o remetente e o assunto das novas mensagens; eles são enviados ao celular."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "E-mails não lidos nas suas contas IMAP: uma contagem por conta e pasta e, se você ativar, as mensagens mais recentes, para abrir ou marcar como lidas (configure as contas em Configurações › Geral › E-mail, veja docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "Listar as mensagens não lidas mais recentes (o celular recebe o remetente e o assunto)",
      "Tap a message to open it in the computer's browser (Gmail)": "Tocar em uma mensagem para abri-la no navegador do computador (Gmail)",
      "Button that marks a message as read": "Botão que marca uma mensagem como lida",
      "📬 New mail → notification": "📬 Novo e-mail → notificação"
    }
  },
  "nl": {
    "strings": {
      "w.mail.nothing": "Geen ongelezen e-mail",
      "w.mail.noSubject": "(geen onderwerp)",
      "w.mail.markRead": "Markeren als gelezen: {subject}",
      "w.mail.undo": "Ongedaan maken",
      "w.mail.readFailed": "Kon het niet als gelezen markeren",
      "s.mail.days": "Alleen de laatste … dagen (0 = alle)",
      "s.mail.primary": "Alleen het tabblad Primair (Gmail)",
      "s.r.sn.c.mail-new": "er nieuwe e-mail binnenkomt",
      "s.r.mailMatch": "elk account of elke afzender (of: werk|ana@example.com)",
      "s.r.mailHint": "In de tekst zijn {from} en {subject} de afzender en het onderwerp van de nieuwe berichten; ze worden naar de telefoon gestuurd."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "Ongelezen e-mail in je IMAP-accounts: een telling per account en map en, als je dat aanzet, de nieuwste berichten, om te openen of als gelezen te markeren (stel de accounts in onder Instellingen › Algemeen › E-mail, zie docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "De nieuwste ongelezen berichten tonen (de telefoon krijgt afzender en onderwerp)",
      "Tap a message to open it in the computer's browser (Gmail)": "Tik op een bericht om het in de browser van de computer te openen (Gmail)",
      "Button that marks a message as read": "Knop die een bericht als gelezen markeert",
      "📬 New mail → notification": "📬 Nieuwe e-mail → melding"
    }
  },
  "pl": {
    "strings": {
      "w.mail.nothing": "Brak nieprzeczytanej poczty",
      "w.mail.noSubject": "(bez tematu)",
      "w.mail.markRead": "Oznacz jako przeczytane: {subject}",
      "w.mail.undo": "Cofnij",
      "w.mail.readFailed": "Nie udało się oznaczyć jako przeczytane",
      "s.mail.days": "Tylko ostatnie … dni (0 = wszystkie)",
      "s.mail.primary": "Tylko karta Główne (Gmail)",
      "s.r.sn.c.mail-new": "przychodzi nowa poczta",
      "s.r.mailMatch": "dowolne konto lub nadawca (lub: praca|ana@example.com)",
      "s.r.mailHint": "W tekście {from} i {subject} to nadawca i temat nowych wiadomości; są wysyłane do telefonu."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "Nieprzeczytana poczta na twoich kontach IMAP: liczba dla każdego konta i folderu oraz, jeśli to włączysz, najnowsze wiadomości, które można otworzyć lub oznaczyć jako przeczytane (konta ustaw w Ustawienia › Ogólne › Poczta, zob. docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "Pokazuj listę najnowszych nieprzeczytanych wiadomości (telefon dostaje nadawcę i temat)",
      "Tap a message to open it in the computer's browser (Gmail)": "Dotknij wiadomości, aby otworzyć ją w przeglądarce komputera (Gmail)",
      "Button that marks a message as read": "Przycisk oznaczający wiadomość jako przeczytaną",
      "📬 New mail → notification": "📬 Nowa poczta → powiadomienie"
    }
  },
  "ru": {
    "strings": {
      "w.mail.nothing": "Непрочитанной почты нет",
      "w.mail.noSubject": "(без темы)",
      "w.mail.markRead": "Отметить прочитанным: {subject}",
      "w.mail.undo": "Отменить",
      "w.mail.readFailed": "Не удалось отметить прочитанным",
      "s.mail.days": "Только за последние … дн. (0 = все)",
      "s.mail.primary": "Только вкладка «Несортированные» (Gmail)",
      "s.r.sn.c.mail-new": "приходит новая почта",
      "s.r.mailMatch": "любая учётная запись или отправитель (или: работа|ana@example.com)",
      "s.r.mailHint": "В тексте {from} и {subject} — отправитель и тема новых писем; они отправляются на телефон."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "Непрочитанная почта в ваших учётных записях IMAP: счётчик для каждой записи и папки, а если включить — и самые новые письма, чтобы открыть их или отметить прочитанными (настройте записи в Настройки › Общие › Почта, см. docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "Показывать список новейших непрочитанных писем (телефон получает отправителя и тему)",
      "Tap a message to open it in the computer's browser (Gmail)": "Коснуться письма, чтобы открыть его в браузере компьютера (Gmail)",
      "Button that marks a message as read": "Кнопка, отмечающая письмо прочитанным",
      "📬 New mail → notification": "📬 Новая почта → уведомление"
    }
  },
  "uk": {
    "strings": {
      "w.mail.nothing": "Непрочитаної пошти немає",
      "w.mail.noSubject": "(без теми)",
      "w.mail.markRead": "Позначити прочитаним: {subject}",
      "w.mail.undo": "Скасувати",
      "w.mail.readFailed": "Не вдалося позначити прочитаним",
      "s.mail.days": "Лише за останні … дн. (0 = усі)",
      "s.mail.primary": "Лише вкладка «Основні» (Gmail)",
      "s.r.sn.c.mail-new": "надходить нова пошта",
      "s.r.mailMatch": "будь-який обліковий запис або відправник (або: робота|ana@example.com)",
      "s.r.mailHint": "У тексті {from} і {subject} — відправник і тема нових листів; вони надсилаються на телефон."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "Непрочитана пошта у ваших облікових записах IMAP: лічильник для кожного запису й теки, а якщо ввімкнути — і найновіші листи, щоб відкрити їх або позначити прочитаними (налаштуйте записи в Налаштування › Загальні › Пошта, див. docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "Показувати список найновіших непрочитаних листів (телефон отримує відправника й тему)",
      "Tap a message to open it in the computer's browser (Gmail)": "Торкнутися листа, щоб відкрити його в браузері комп'ютера (Gmail)",
      "Button that marks a message as read": "Кнопка, що позначає лист прочитаним",
      "📬 New mail → notification": "📬 Нова пошта → сповіщення"
    }
  },
  "cs": {
    "strings": {
      "w.mail.nothing": "Žádná nepřečtená pošta",
      "w.mail.noSubject": "(bez předmětu)",
      "w.mail.markRead": "Označit jako přečtené: {subject}",
      "w.mail.undo": "Vrátit zpět",
      "w.mail.readFailed": "Nepodařilo se označit jako přečtené",
      "s.mail.days": "Jen posledních … dní (0 = všechny)",
      "s.mail.primary": "Jen karta Primární (Gmail)",
      "s.r.sn.c.mail-new": "přijde nová pošta",
      "s.r.mailMatch": "jakýkoli účet nebo odesílatel (nebo: prace|ana@example.com)",
      "s.r.mailHint": "V textu jsou {from} a {subject} odesílatel a předmět nových zpráv; posílají se do telefonu."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "Nepřečtená pošta ve vašich účtech IMAP: počet pro každý účet a složku, a pokud to zapnete, i nejnovější zprávy, které lze otevřít nebo označit jako přečtené (účty nastavte v Nastavení › Obecné › Pošta, viz docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "Vypsat nejnovější nepřečtené zprávy (telefon dostane odesílatele a předmět)",
      "Tap a message to open it in the computer's browser (Gmail)": "Klepnutím na zprávu ji otevřít v prohlížeči počítače (Gmail)",
      "Button that marks a message as read": "Tlačítko, které označí zprávu jako přečtenou",
      "📬 New mail → notification": "📬 Nová pošta → upozornění"
    }
  },
  "ro": {
    "strings": {
      "w.mail.nothing": "Niciun e-mail necitit",
      "w.mail.noSubject": "(fără subiect)",
      "w.mail.markRead": "Marchează drept citit: {subject}",
      "w.mail.undo": "Anulează",
      "w.mail.readFailed": "Nu s-a putut marca drept citit",
      "s.mail.days": "Doar ultimele … zile (0 = toate)",
      "s.mail.primary": "Doar fila Principal (Gmail)",
      "s.r.sn.c.mail-new": "sosește un e-mail nou",
      "s.r.mailMatch": "orice cont sau expeditor (sau: munca|ana@example.com)",
      "s.r.mailHint": "În text, {from} și {subject} sunt expeditorul și subiectul mesajelor noi; sunt trimise la telefon."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "E-mailuri necitite în conturile tale IMAP: o numărătoare pentru fiecare cont și dosar și, dacă activezi, cele mai noi mesaje, pe care le poți deschide sau marca drept citite (configurează conturile în Setări › General › E-mail, vezi docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "Listează cele mai noi mesaje necitite (telefonul primește expeditorul și subiectul)",
      "Tap a message to open it in the computer's browser (Gmail)": "Atinge un mesaj ca să-l deschizi în browserul computerului (Gmail)",
      "Button that marks a message as read": "Buton care marchează un mesaj drept citit",
      "📬 New mail → notification": "📬 E-mail nou → notificare"
    }
  },
  "el": {
    "strings": {
      "w.mail.nothing": "Δεν υπάρχει μη αναγνωσμένη αλληλογραφία",
      "w.mail.noSubject": "(χωρίς θέμα)",
      "w.mail.markRead": "Σήμανση ως αναγνωσμένο: {subject}",
      "w.mail.undo": "Αναίρεση",
      "w.mail.readFailed": "Δεν ήταν δυνατή η σήμανση ως αναγνωσμένο",
      "s.mail.days": "Μόνο οι τελευταίες … ημέρες (0 = όλες)",
      "s.mail.primary": "Μόνο η καρτέλα Κύρια (Gmail)",
      "s.r.sn.c.mail-new": "έρχεται νέα αλληλογραφία",
      "s.r.mailMatch": "οποιοσδήποτε λογαριασμός ή αποστολέας (ή: δουλειά|ana@example.com)",
      "s.r.mailHint": "Στο κείμενο, τα {from} και {subject} είναι ο αποστολέας και το θέμα των νέων μηνυμάτων· στέλνονται στο τηλέφωνο."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "Μη αναγνωσμένη αλληλογραφία στους λογαριασμούς IMAP σας: ένας αριθμός για κάθε λογαριασμό και φάκελο και, αν το ενεργοποιήσετε, τα νεότερα μηνύματα, για άνοιγμα ή σήμανση ως αναγνωσμένα (ρυθμίστε τους λογαριασμούς στις Ρυθμίσεις › Γενικά › Αλληλογραφία, δείτε docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "Λίστα με τα νεότερα μη αναγνωσμένα μηνύματα (το τηλέφωνο λαμβάνει αποστολέα και θέμα)",
      "Tap a message to open it in the computer's browser (Gmail)": "Πάτημα σε μήνυμα για άνοιγμα στον περιηγητή του υπολογιστή (Gmail)",
      "Button that marks a message as read": "Κουμπί που σημειώνει ένα μήνυμα ως αναγνωσμένο",
      "📬 New mail → notification": "📬 Νέα αλληλογραφία → ειδοποίηση"
    }
  },
  "vi": {
    "strings": {
      "w.mail.nothing": "Không có thư chưa đọc",
      "w.mail.noSubject": "(không có chủ đề)",
      "w.mail.markRead": "Đánh dấu đã đọc: {subject}",
      "w.mail.undo": "Hoàn tác",
      "w.mail.readFailed": "Không thể đánh dấu đã đọc",
      "s.mail.days": "Chỉ … ngày gần nhất (0 = tất cả)",
      "s.mail.primary": "Chỉ thẻ Chính (Gmail)",
      "s.r.sn.c.mail-new": "có thư mới đến",
      "s.r.mailMatch": "tài khoản hoặc người gửi bất kỳ (hoặc: congviec|ana@example.com)",
      "s.r.mailHint": "Trong văn bản, {from} và {subject} là người gửi và chủ đề của thư mới; chúng được gửi tới điện thoại."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "Thư chưa đọc trong các tài khoản IMAP của bạn: số đếm cho từng tài khoản và thư mục và, nếu bạn bật, các thư mới nhất, để mở hoặc đánh dấu đã đọc (thiết lập tài khoản trong Cài đặt › Chung › Thư, xem docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "Liệt kê các thư chưa đọc mới nhất (điện thoại nhận người gửi và chủ đề)",
      "Tap a message to open it in the computer's browser (Gmail)": "Chạm vào thư để mở trong trình duyệt của máy tính (Gmail)",
      "Button that marks a message as read": "Nút đánh dấu một thư là đã đọc",
      "📬 New mail → notification": "📬 Thư mới → thông báo"
    }
  },
  "id": {
    "strings": {
      "w.mail.nothing": "Tidak ada surel belum dibaca",
      "w.mail.noSubject": "(tanpa subjek)",
      "w.mail.markRead": "Tandai sudah dibaca: {subject}",
      "w.mail.undo": "Urungkan",
      "w.mail.readFailed": "Tidak dapat menandainya sudah dibaca",
      "s.mail.days": "Hanya … hari terakhir (0 = semua)",
      "s.mail.primary": "Hanya tab Utama (Gmail)",
      "s.r.sn.c.mail-new": "surel baru masuk",
      "s.r.mailMatch": "akun atau pengirim apa pun (atau: kerja|ana@example.com)",
      "s.r.mailHint": "Dalam teks, {from} dan {subject} adalah pengirim dan subjek pesan baru; keduanya dikirim ke ponsel."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "Surel belum dibaca di akun IMAP Anda: jumlah per akun dan folder dan, jika diaktifkan, pesan terbaru, untuk dibuka atau ditandai sudah dibaca (atur akun di Pengaturan › Umum › Surel, lihat docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "Tampilkan daftar pesan belum dibaca terbaru (ponsel menerima pengirim dan subjeknya)",
      "Tap a message to open it in the computer's browser (Gmail)": "Ketuk pesan untuk membukanya di peramban komputer (Gmail)",
      "Button that marks a message as read": "Tombol yang menandai pesan sudah dibaca",
      "📬 New mail → notification": "📬 Surel baru → notifikasi"
    }
  },
  "th": {
    "strings": {
      "w.mail.nothing": "ไม่มีอีเมลที่ยังไม่ได้อ่าน",
      "w.mail.noSubject": "(ไม่มีหัวเรื่อง)",
      "w.mail.markRead": "ทำเครื่องหมายว่าอ่านแล้ว: {subject}",
      "w.mail.undo": "เลิกทำ",
      "w.mail.readFailed": "ทำเครื่องหมายว่าอ่านแล้วไม่สำเร็จ",
      "s.mail.days": "เฉพาะ … วันล่าสุด (0 = ทั้งหมด)",
      "s.mail.primary": "เฉพาะแท็บหลัก (Gmail)",
      "s.r.sn.c.mail-new": "มีอีเมลใหม่เข้ามา",
      "s.r.mailMatch": "บัญชีหรือผู้ส่งใดก็ได้ (หรือ: งาน|ana@example.com)",
      "s.r.mailHint": "ในข้อความ {from} และ {subject} คือผู้ส่งและหัวเรื่องของอีเมลใหม่ ซึ่งจะถูกส่งไปยังโทรศัพท์"
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "อีเมลที่ยังไม่ได้อ่านในบัญชี IMAP ของคุณ: จำนวนของแต่ละบัญชีและโฟลเดอร์ และหากเปิดไว้ ก็มีข้อความล่าสุดให้เปิดหรือทำเครื่องหมายว่าอ่านแล้ว (ตั้งค่าบัญชีใน การตั้งค่า › ทั่วไป › อีเมล ดู docs/MAIL.md)",
      "List the newest unread messages (the phone gets their sender and subject)": "แสดงรายการข้อความล่าสุดที่ยังไม่ได้อ่าน (โทรศัพท์จะได้รับผู้ส่งและหัวเรื่อง)",
      "Tap a message to open it in the computer's browser (Gmail)": "แตะข้อความเพื่อเปิดในเบราว์เซอร์ของคอมพิวเตอร์ (Gmail)",
      "Button that marks a message as read": "ปุ่มที่ทำเครื่องหมายข้อความว่าอ่านแล้ว",
      "📬 New mail → notification": "📬 อีเมลใหม่ → การแจ้งเตือน"
    }
  },
  "hi": {
    "strings": {
      "w.mail.nothing": "कोई बिना पढ़ा मेल नहीं",
      "w.mail.noSubject": "(कोई विषय नहीं)",
      "w.mail.markRead": "पढ़ा हुआ चिह्नित करें: {subject}",
      "w.mail.undo": "पूर्ववत करें",
      "w.mail.readFailed": "पढ़ा हुआ चिह्नित नहीं हो सका",
      "s.mail.days": "केवल पिछले … दिन (0 = सभी)",
      "s.mail.primary": "केवल मुख्य टैब (Gmail)",
      "s.r.sn.c.mail-new": "नया मेल आता है",
      "s.r.mailMatch": "कोई भी खाता या भेजने वाला (या: काम|ana@example.com)",
      "s.r.mailHint": "टेक्स्ट में {from} और {subject} नए संदेशों के भेजने वाले और विषय हैं; ये फ़ोन पर भेजे जाते हैं।"
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "आपके IMAP खातों में बिना पढ़े मेल: हर खाते और फ़ोल्डर की गिनती और, चालू करने पर, सबसे नए संदेश, जिन्हें खोला या पढ़ा हुआ चिह्नित किया जा सकता है (खाते सेटिंग्स › सामान्य › मेल में सेट करें, देखें docs/MAIL.md)।",
      "List the newest unread messages (the phone gets their sender and subject)": "सबसे नए बिना पढ़े संदेशों की सूची दिखाएँ (फ़ोन को भेजने वाला और विषय मिलते हैं)",
      "Tap a message to open it in the computer's browser (Gmail)": "संदेश को कंप्यूटर के ब्राउज़र में खोलने के लिए उस पर टैप करें (Gmail)",
      "Button that marks a message as read": "संदेश को पढ़ा हुआ चिह्नित करने वाला बटन",
      "📬 New mail → notification": "📬 नया मेल → अधिसूचना"
    }
  },
  "ja": {
    "strings": {
      "w.mail.nothing": "未読メールはありません",
      "w.mail.noSubject": "（件名なし）",
      "w.mail.markRead": "既読にする：{subject}",
      "w.mail.undo": "元に戻す",
      "w.mail.readFailed": "既読にできませんでした",
      "s.mail.days": "直近 … 日間のみ（0 = すべて）",
      "s.mail.primary": "「メイン」タブのみ（Gmail）",
      "s.r.sn.c.mail-new": "新しいメールが届く",
      "s.r.mailMatch": "任意のアカウントまたは差出人（または：work|ana@example.com）",
      "s.r.mailHint": "テキスト内の {from} と {subject} は新着メッセージの差出人と件名です。電話に送信されます。"
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "IMAP アカウントの未読メール：アカウントとフォルダーごとの件数と、有効にすると最新のメッセージを表示し、開いたり既読にしたりできます（設定 › 一般 › メール でアカウントを設定。docs/MAIL.md を参照）。",
      "List the newest unread messages (the phone gets their sender and subject)": "最新の未読メッセージを一覧表示（差出人と件名が電話に送られます）",
      "Tap a message to open it in the computer's browser (Gmail)": "メッセージをタップしてコンピューターのブラウザーで開く（Gmail）",
      "Button that marks a message as read": "メッセージを既読にするボタン",
      "📬 New mail → notification": "📬 新着メール→通知"
    }
  },
  "ko": {
    "strings": {
      "w.mail.nothing": "읽지 않은 메일 없음",
      "w.mail.noSubject": "(제목 없음)",
      "w.mail.markRead": "읽음으로 표시: {subject}",
      "w.mail.undo": "실행 취소",
      "w.mail.readFailed": "읽음으로 표시하지 못했습니다",
      "s.mail.days": "최근 …일만 (0 = 전체)",
      "s.mail.primary": "기본 탭만 (Gmail)",
      "s.r.sn.c.mail-new": "새 메일이 도착함",
      "s.r.mailMatch": "모든 계정 또는 보낸 사람 (또는: work|ana@example.com)",
      "s.r.mailHint": "텍스트에서 {from} 및 {subject}은(는) 새 메시지의 보낸 사람과 제목이며, 휴대폰으로 전송됩니다."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "IMAP 계정의 읽지 않은 메일: 계정과 폴더별 개수와, 켜면 최신 메시지를 보여 주며 열거나 읽음으로 표시할 수 있습니다 (설정 › 일반 › 메일에서 계정 설정, docs/MAIL.md 참고).",
      "List the newest unread messages (the phone gets their sender and subject)": "읽지 않은 최신 메시지 목록 표시 (보낸 사람과 제목이 휴대폰으로 전송됨)",
      "Tap a message to open it in the computer's browser (Gmail)": "메시지를 탭하면 컴퓨터 브라우저에서 열기 (Gmail)",
      "Button that marks a message as read": "메시지를 읽음으로 표시하는 버튼",
      "📬 New mail → notification": "📬 새 메일 → 알림"
    }
  },
  "zh": {
    "strings": {
      "w.mail.nothing": "没有未读邮件",
      "w.mail.noSubject": "（无主题）",
      "w.mail.markRead": "标记为已读：{subject}",
      "w.mail.undo": "撤销",
      "w.mail.readFailed": "无法标记为已读",
      "s.mail.days": "仅最近 … 天（0 = 全部）",
      "s.mail.primary": "仅“主要”标签页（Gmail）",
      "s.r.sn.c.mail-new": "收到新邮件",
      "s.r.mailMatch": "任意账户或发件人（或：work|ana@example.com）",
      "s.r.mailHint": "在文本中，{from} 和 {subject} 是新邮件的发件人和主题；它们会发送到手机。"
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "你的 IMAP 账户中的未读邮件：每个账户和文件夹的数量；开启后还会列出最新邮件，可打开或标记为已读（在 设置 › 通用 › 邮件 中设置账户，见 docs/MAIL.md）。",
      "List the newest unread messages (the phone gets their sender and subject)": "列出最新的未读邮件（手机会收到发件人和主题）",
      "Tap a message to open it in the computer's browser (Gmail)": "点按邮件即可在电脑的浏览器中打开（Gmail）",
      "Button that marks a message as read": "将邮件标记为已读的按钮",
      "📬 New mail → notification": "📬 新邮件 → 通知"
    }
  },
  "zh-Hant": {
    "strings": {
      "w.mail.nothing": "沒有未讀郵件",
      "w.mail.noSubject": "（無主旨）",
      "w.mail.markRead": "標記為已讀：{subject}",
      "w.mail.undo": "復原",
      "w.mail.readFailed": "無法標記為已讀",
      "s.mail.days": "僅最近 … 天（0 = 全部）",
      "s.mail.primary": "僅「主要」分頁（Gmail）",
      "s.r.sn.c.mail-new": "收到新郵件",
      "s.r.mailMatch": "任何帳戶或寄件者（或：work|ana@example.com）",
      "s.r.mailHint": "在文字中，{from} 和 {subject} 是新郵件的寄件者和主旨；它們會傳送到手機。"
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "你的 IMAP 帳戶中的未讀郵件：每個帳戶和資料夾的數量；開啟後還會列出最新郵件，可開啟或標記為已讀（在 設定 › 一般 › 郵件 中設定帳戶，請參閱 docs/MAIL.md）。",
      "List the newest unread messages (the phone gets their sender and subject)": "列出最新的未讀郵件（手機會收到寄件者和主旨）",
      "Tap a message to open it in the computer's browser (Gmail)": "輕觸郵件即可在電腦的瀏覽器中開啟（Gmail）",
      "Button that marks a message as read": "將郵件標記為已讀的按鈕",
      "📬 New mail → notification": "📬 新郵件 → 通知"
    }
  },
  "ar": {
    "strings": {
      "w.mail.nothing": "لا توجد رسائل غير مقروءة",
      "w.mail.noSubject": "(بلا موضوع)",
      "w.mail.markRead": "تعليم كمقروءة: {subject}",
      "w.mail.undo": "تراجع",
      "w.mail.readFailed": "تعذّر تعليمها كمقروءة",
      "s.mail.days": "آخر … أيام فقط (0 = الكل)",
      "s.mail.primary": "علامة التبويب \"الأساسية\" فقط (Gmail)",
      "s.r.sn.c.mail-new": "يصل بريد جديد",
      "s.r.mailMatch": "أي حساب أو مرسِل (أو: عمل|ana@example.com)",
      "s.r.mailHint": "في النص، {from} و{subject} هما مرسِل الرسائل الجديدة وموضوعها؛ ويُرسلان إلى الهاتف."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "البريد غير المقروء في حسابات IMAP الخاصة بك: عدد لكل حساب ومجلد، وأحدث الرسائل إن فعّلتها، لفتحها أو تعليمها كمقروءة (اضبط الحسابات من الإعدادات › عام › البريد، راجع docs/MAIL.md).",
      "List the newest unread messages (the phone gets their sender and subject)": "عرض أحدث الرسائل غير المقروءة (يتلقى الهاتف المرسِل والموضوع)",
      "Tap a message to open it in the computer's browser (Gmail)": "المس رسالة لفتحها في متصفح الكمبيوتر (Gmail)",
      "Button that marks a message as read": "زر يعلّم الرسالة كمقروءة",
      "📬 New mail → notification": "📬 بريد جديد → إشعار"
    }
  },
  "fa": {
    "strings": {
      "w.mail.nothing": "ایمیل خوانده‌نشده‌ای نیست",
      "w.mail.noSubject": "(بدون موضوع)",
      "w.mail.markRead": "علامت خوانده‌شده: {subject}",
      "w.mail.undo": "واگرد",
      "w.mail.readFailed": "خوانده‌شده علامت نخورد",
      "s.mail.days": "فقط … روز گذشته (0 = همه)",
      "s.mail.primary": "فقط زبانهٔ اصلی (Gmail)",
      "s.r.sn.c.mail-new": "ایمیل تازه‌ای می‌رسد",
      "s.r.mailMatch": "هر حساب یا فرستنده‌ای (یا: work|ana@example.com)",
      "s.r.mailHint": "در متن، {from} و {subject} فرستنده و موضوع پیام‌های تازه‌اند؛ به گوشی فرستاده می‌شوند."
    },
    "catalog": {
      "Unread mail in your IMAP accounts: a count for each account and folder and, if you turn it on, the newest messages, to open or to mark as read (set the accounts up in Settings › General › Mail, see docs/MAIL.md).": "ایمیل‌های خوانده‌نشده در حساب‌های IMAP شما: یک شمارش برای هر حساب و پوشه و، اگر روشن کنید، تازه‌ترین پیام‌ها، برای باز کردن یا علامت خوانده‌شده زدن (حساب‌ها را در تنظیمات › عمومی › ایمیل تنظیم کنید، docs/MAIL.md را ببینید).",
      "List the newest unread messages (the phone gets their sender and subject)": "فهرست تازه‌ترین پیام‌های خوانده‌نشده (گوشی فرستنده و موضوع را دریافت می‌کند)",
      "Tap a message to open it in the computer's browser (Gmail)": "ضربه روی پیام برای باز کردن آن در مرورگر رایانه (Gmail)",
      "Button that marks a message as read": "دکمه‌ای که پیام را خوانده‌شده علامت می‌زند",
      "📬 New mail → notification": "📬 ایمیل تازه → اعلان"
    }
  }
}));
