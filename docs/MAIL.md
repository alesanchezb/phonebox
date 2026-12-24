# Mail

The **Mail** widget shows how many messages are unread in your IMAP accounts: a count for each account and, when you
count more than one folder, for each folder. If you turn it on, it also lists the newest of them, to open on the computer
or to mark as read. Two rules go with it: **there is unread mail** and **new mail arrives** can show a page or a
notification.

Unless you ask for more it reads counts only: the agent never opens a folder, never reads a sender or a subject, and never
marks anything read. It never reads the text of a message, whatever you turn on.

## Set it up

1. Make an **app password** for the account. Gmail, iCloud, Yahoo, Fastmail and most other providers need one for IMAP
   when the account has two-step sign-in (Gmail: **Google Account › Security › App passwords**). Use the provider's
   IMAP server name, for example `imap.gmail.com`, `imap.mail.me.com`, `imap.mail.yahoo.com` or `imap.fastmail.com`.
2. In **Settings › General › Mail**, turn on **Check unread mail** and press **Add an account**.
3. Enter a name for the account (it is what the phone shows), the IMAP server, the port (993; 143 with **STARTTLS**),
   your user name (usually the address), the app password and, if you want more than the inbox, the folders separated by
   commas (for example `INBOX, Clients`). Press **Test**: it signs in once and says how many messages are unread.
4. Save, and add a **Mail** widget (Web & data) to a page, or a rule with **there is unread mail** or **new mail
   arrives**.

An inbox with thousands of unread messages always has unread mail, so its count says little. Two settings of an account
leave the rest out, for the widget and for both rules: **Only the last … days**, by the day a message arrived, and, for
Gmail, **Only the Primary tab**, without Promotions, Social, Updates and Forums.

Microsoft 365 and Outlook.com accounts need OAuth instead of a password, which is not supported yet.

## What it does, and what reaches the phone

- Every 2 minutes by default (**Count every**, never less than 60 seconds), only while Mail is on and a Mail widget on an
  enabled page shows the account or an enabled rule names it, the agent connects to the server over TLS, signs in, asks
  `STATUS folder (UNSEEN)` for each folder and signs out. One count serves every phone.
- TLS is required: port 993 is TLS from the start, and with **STARTTLS** the upgrade must succeed before the password is
  sent. The server's certificate is always checked, with no way to skip the check, and so is whether it was revoked:
  see [Secure connection failed](#secure-connection-failed).
- `STATUS` does not open the folder, so nothing in it can be marked read, and no message is fetched.
- Two things need more than `STATUS`: an account that counts only some of its mail, and one whose messages a widget lists or
  a **new mail arrives** rule watches. There the agent opens each folder with `EXAMINE`, which is read-only, and searches it
  for unread messages. Only for a list or that rule it also fetches the envelope (sender, subject, date) of the newest 20 in
  each folder, once for each message, and keeps it in memory, never on disk or in the log. It never fetches a message's text.
- After the server refuses the password, the account is not counted again until you change the account's settings. Other
  failures are retried after 60 seconds, then twice as long each time, up to **Count every**. Restarting the agent and
  pressing **Test** each sign in once more with the saved password, so a server that locks an account after a few
  refused sign-ins can still lock it: fix the password before you try again.
- An account name cannot hold "," or "|", which separate names in a widget's and a rule's list.
- An account with no name is called "Mail" (then "Mail 2"…), never its user name. When two accounts have the same name,
  the later one gets the first free number, and an account keeps the name a widget or a rule already uses.
- The server, the user name and the password stay on this computer. The password is write-only: the settings page never
  shows it again. None of them reach the phone, the log or an error message.
- The phone gets each account's name, its folders' names and unread counts, the kind of a failure (sign-in refused,
  secure connection failed, server not reachable, folder not found) and when it was counted. Senders and subjects reach it
  only through the widget option and the rule below.

## Secure connection failed

**secure connection failed** means the agent did not get a secure connection it could trust, so it never sent the
password: it is not a wrong password, and changing the password will not fix it (a refused password shows **sign-in
refused** instead). The usual causes:

- The certificate could not be checked for revocation. Besides the certificate itself, the agent asks whether it was
  revoked, at the OCSP or CRL addresses the certificate names (servers of the authority that issued it, not of your mail
  provider). On a network that blocks or cannot reach them, such as some company networks, proxies or firewalls, the
  check fails and so does the count. Allow those addresses, or try from another network to confirm it.
  On macOS the system checks revocation only through OCSP and never downloads a CRL, so for a certificate that names
  only a CRL (Gmail's, many Let's Encrypt ones) the answer is "unknown": there, and only for that answer, the agent
  accepts the certificate. A revoked, expired, untrusted or misnamed certificate is still refused.
- The certificate does not match the server name, has expired, or is self-signed.
- With **STARTTLS**, the server does not offer the upgrade.

## Widget options

- **Accounts to show**: account names separated by commas; empty shows every account.
- **Show each folder's count** (on by default): with more than one folder, a line for each under the account.
- **List the newest unread messages** (off by default): the sender (the address when there is no name), the subject and the
  time of up to 40 messages, newest first. A low widget has a line for each, and one row high shows the newest alone. The
  phone gets them for this widget only, and keeps them in memory while it shows them.
- **Tap a message to open it in the computer's browser** (off by default; Gmail only): the link is a search for the
  message's Message-ID in that account, so the browser has to be signed in to it, and it carries the account's address so
  that Gmail opens the right one. The phone sends the message's id, never a link. Other providers have no page to find a
  message by its Message-ID.
- **Button that marks a message as read** (off by default): the message leaves the list three seconds after the tap, and a
  second tap before that takes it back. For this the agent opens the message's folder for writing, and sets only that
  message's `\Seen` flag.

## The rules

**there is unread mail** holds while an account it names has unread messages. Its text field takes account names
separated by `|`; empty means any account. The rule's text says how many are unread, never who sent them.

**new mail arrives** acts once for each message that arrives (once for those that one count finds together), and is the one
for a notification: mail that was already unread when the agent started to look is not new. It holds until the messages are read, for ten minutes at most, so a page
it shows **only while** it holds goes away again. New mail is seen at the next count: set **Count every** to 60 to hear of it
sooner.

- Its text field takes names of accounts, and parts of a sender's name or address, separated by `|`: `work|ana@example.com`
  is any mail to the account *work*, and Ana's to any account. Empty means all new mail.
- `{detail}` is a count ("Work: 2 new messages").
- In the text of a notification, `{from}` and `{subject}` are the senders and subjects of the new messages, up to three of
  them and the number of the others: `{from}: {subject}` shows "Ana Ruiz: Invoice for December". They are sent to the phone,
  like the rest of the notification, only when you write them there. They are never written to the log, and in a pushed
  value they are not filled in.

## Turning it off

Turn off **Check unread mail**, remove the account, or remove the widget and the rule. The previous password stays in
`config.json.bak` until the next save, so to retire one, revoke the app password at your provider.
