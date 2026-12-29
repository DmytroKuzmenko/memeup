import { LegalInfo } from '../../core/api/models';
import { Language } from '../../core/i18n/languages';

/**
 * The privacy policy. It describes what the code does, so change it together with the code:
 * docs/ACCOUNT-DELETION.md lists the stored data. The German text is authoritative; keep all three in step.
 * It lives here and not in i18n/*.json so that only visitors of this page download it.
 */
export interface PrivacySection {
  id: string;
  title: string;
  paragraphs: string[];
}

/** Without `info` (still loading, or the request failed) nothing is claimed about the services in use. */
export function privacyText(language: Language, info: LegalInfo | null): PrivacySection[] {
  return TEXTS[language](info);
}

const TEXTS: Record<Language, (info: LegalInfo | null) => PrivacySection[]> = {
  de: (info) => [
    {
      id: 'summary',
      title: 'Kurz gesagt',
      paragraphs: [
        'MemeUp zeigt keine Werbung, nutzt keine Analyse- oder Trackingdienste und verkauft keine Daten. Die App selbst setzt keine Cookies.',
        'Du kannst ohne E-Mail-Adresse spielen und dein Konto jederzeit auf der Seite „Konto“ löschen.',
      ],
    },
    {
      id: 'visit',
      title: 'Besuch der Website',
      paragraphs: [
        'Alle Aufrufe laufen über Cloudflare (Cloudflare, Inc., USA). Cloudflare schützt die Seite vor Angriffen und verarbeitet dafür deine IP-Adresse, die aufgerufene Adresse und Angaben zu deinem Browser. Dein Browser kann außerdem Berichte über fehlgeschlagene Verbindungen an Cloudflare senden. Dabei können Daten in die USA gelangen. Cloudflare gibt an, nach dem EU-US Data Privacy Framework zertifiziert zu sein, und sieht zusätzlich EU-Standardvertragsklauseln vor.',
        ...(info
          ? [
              info.hostingProvider
                ? `Unser Server steht bei einem Hosting-Anbieter: ${info.hostingProvider}.`
                : 'Unser Server steht bei einem Hosting-Anbieter.',
            ]
          : []),
        'Unser Webserver protokolliert Zeitpunkt, aufgerufene Adresse, Ergebnis und Browserkennung, aber keine IP-Adresse. Um Missbrauch zu begrenzen, zählt die App Anfragen je IP-Adresse oder Konto. Diese Zähler liegen nur kurz im Arbeitsspeicher. Technische Fehlerprotokolle können in seltenen Fällen eine E-Mail-Adresse oder eine interne Kontonummer enthalten. Wir löschen sie, sobald sie für die Fehlersuche nicht mehr nötig sind.',
        'Rechtsgrundlage ist Art. 6 Abs. 1 lit. f DSGVO. Unser berechtigtes Interesse ist ein sicherer und zuverlässiger Betrieb.',
      ],
    },
    {
      id: 'account',
      title: 'Konto und Rangliste',
      paragraphs: [
        'Startest du als Gast, legen wir ein Konto mit einer zufälligen Nummer an, ohne Namen und E-Mail-Adresse. Bei der Registrierung speichern wir deine E-Mail-Adresse, dein Passwort als Hash (nie im Klartext) und, wenn du möchtest, einen Anzeigenamen.',
        'Die Rangliste zeigt anderen Spielenden deinen Anzeigenamen und deine Punkte. Ohne Anzeigenamen steht dort ein Pseudonym wie „Gast 4F2A“. Deine E-Mail-Adresse zeigen wir dort nie.',
        'Eine Anmeldung bleibt bis zu 30 Tage nach der letzten Nutzung gültig. Dafür speichern wir einen Hash des Anmeldeschlüssels. Außerdem zählen wir falsche Passworteingaben, um dein Konto vor fremdem Zugriff zu schützen.',
        'Wir speichern diese Daten, bis du dein Konto löschst. Ein Gastkonto solltest du löschen, bevor du dich abmeldest, denn danach kommst du nicht mehr hinein.',
        'Rechtsgrundlage ist Art. 6 Abs. 1 lit. b DSGVO (Nutzung der App).',
      ],
    },
    {
      id: 'game',
      title: 'Spielstand',
      paragraphs: [
        'Wir speichern deinen Fortschritt und deine Punkte sowie zu jedem Versuch Aufgabe, Zeitpunkt, Dauer, Ergebnis und Browserkennung.',
        'Fortschritt und Punkte brauchen wir für das Spiel (Art. 6 Abs. 1 lit. b DSGVO). Das Protokoll der Versuche hilft uns, Fehler zu finden und Aufgaben zu verbessern (Art. 6 Abs. 1 lit. f DSGVO). Beides wird mit deinem Konto gelöscht.',
      ],
    },
    {
      id: 'ai',
      title: 'Freie Antworten und KI',
      paragraphs: [
        ...(info ? aiInUse.de(info) : []),
        'Hat eine KI eine Antwort bewertet, speichern wir die Antwort nur als Hash. Bewertung, Rückmeldung und Korrektur bleiben höchstens etwa 90 Tage gespeichert, ohne Verbindung zu deinem Konto. Sie können Wörter aus deiner Antwort wiederholen.',
        'Die Bewertung entscheidet nur über Punkte im Spiel. Schreib bitte keine persönlichen Angaben in deine Antworten.',
        'Rechtsgrundlage ist Art. 6 Abs. 1 lit. b DSGVO.',
      ],
    },
    {
      id: 'reports',
      title: 'Meme melden',
      paragraphs: [
        'Meldest du ein Meme, wird es sofort ausgeblendet und von uns geprüft. Wir speichern den Grund, das Datum, deine Kontonummer, falls du angemeldet bist, und, wenn du sie angibst, deine Nachricht und deinen Kontakt.',
        'Den Kontakt löschen wir, sobald über die Meldung entschieden ist. Grund, Datum und Nachricht bleiben gespeichert. Löschst du dein Konto, entfernen wir auch Kontonummer, Nachricht und Kontakt aus deinen Meldungen. Die übrige Meldung bleibt, damit die Entscheidung nachvollziehbar ist.',
        'Rechtsgrundlage ist Art. 6 Abs. 1 lit. f DSGVO. Unser berechtigtes Interesse ist es, Rechte anderer zu achten und unpassende Inhalte zu entfernen.',
      ],
    },
    ...(info?.email
      ? [
          {
            id: 'contact',
            title: 'E-Mail an uns',
            paragraphs: [
              'Schreibst du uns eine E-Mail, verarbeiten wir deine Adresse und den Inhalt, um dir zu antworten. Die E-Mail läuft über Cloudflare und unseren E-Mail-Anbieter. Dabei können Daten in die USA gelangen.',
              'Wir löschen den Schriftwechsel, sobald dein Anliegen erledigt ist und keine gesetzliche Pflicht zur Aufbewahrung besteht. Rechtsgrundlage ist Art. 6 Abs. 1 lit. f DSGVO. Unser berechtigtes Interesse ist es, Anfragen zu beantworten.',
            ],
          },
        ]
      : []),
    {
      id: 'browser',
      title: 'Speicher in deinem Browser',
      paragraphs: [
        'Die App legt im lokalen Speicher deines Browsers den Anmeldeschlüssel, die gewählte Sprache und die Einstellung für Erklärungen auf Deutsch ab. Das ist für die gewünschten Funktionen nötig (§ 25 Abs. 2 Nr. 2 TDDDG). Beim Abmelden wird der Anmeldeschlüssel entfernt; alles andere kannst du in deinem Browser löschen.',
        'Cloudflare kann zur Abwehr von Angriffen technisch notwendige Cookies setzen.',
      ],
    },
    {
      id: 'rights',
      title: 'Deine Rechte',
      paragraphs: [
        `Du hast das Recht auf Auskunft, Berichtigung, Löschung, Einschränkung der Verarbeitung und Datenübertragbarkeit (Art. 15 bis 20 DSGVO). ${info?.email ? `Schreib uns dafür an ${info.email}. ` : ''}Dein Konto kannst du selbst löschen.`,
        'Widerspruchsrecht: Du kannst der Verarbeitung, die auf Art. 6 Abs. 1 lit. f DSGVO beruht, aus Gründen, die sich aus deiner besonderen Situation ergeben, jederzeit widersprechen (Art. 21 DSGVO).',
        'Du kannst dich bei einer Datenschutz-Aufsichtsbehörde beschweren, zum Beispiel an deinem Wohnort (Art. 77 DSGVO).',
        'Du musst uns keine Daten geben. Ohne Konto, auch ohne Gastkonto, kannst du aber nicht spielen. Entscheidungen mit rechtlicher Wirkung treffen wir nicht automatisiert.',
        'Stand: Dezember 2026',
      ],
    },
  ],

  en: (info) => [
    {
      id: 'summary',
      title: 'In short',
      paragraphs: [
        'MemeUp shows no ads, uses no analytics or tracking services and sells no data. The app itself sets no cookies.',
        'You can play without an email address and delete your account at any time on the “Account” page.',
      ],
    },
    {
      id: 'visit',
      title: 'Visiting the website',
      paragraphs: [
        'All requests go through Cloudflare (Cloudflare, Inc., USA). Cloudflare protects the site against attacks and for that processes your IP address, the address you open and details of your browser. Your browser can also send Cloudflare reports about failed connections. Data can reach the USA in the process. Cloudflare states that it is certified under the EU-US Data Privacy Framework, and also provides for EU standard contractual clauses.',
        ...(info
          ? [
              info.hostingProvider
                ? `Our server is run at a hosting provider: ${info.hostingProvider}.`
                : 'Our server is run at a hosting provider.',
            ]
          : []),
        'Our web server logs the time, the address opened, the result and the browser identification, but no IP address. To limit abuse, the app counts requests per IP address or account. These counters stay in memory for a short time only. In rare cases, technical error logs can contain an email address or an internal account number. We delete them as soon as they are no longer needed to find the fault.',
        'The legal basis is Art. 6(1)(f) GDPR. Our legitimate interest is to run the site safely and reliably.',
      ],
    },
    {
      id: 'account',
      title: 'Account and leaderboard',
      paragraphs: [
        'If you start as a guest, we create an account with a random number, without a name or an email address. If you register, we store your email address, your password as a hash (never as plain text) and, if you like, a display name.',
        'The leaderboard shows your display name and your points to other players. Without a display name it shows a pseudonym such as “Gast 4F2A”. It never shows your email address.',
        'A sign-in stays valid for up to 30 days after the last use. For this we store a hash of the sign-in key. We also count wrong password entries to protect your account against access by others.',
        'We keep this data until you delete your account. Delete a guest account before you sign out, because you cannot get back into it afterwards.',
        'The legal basis is Art. 6(1)(b) GDPR (use of the app).',
      ],
    },
    {
      id: 'game',
      title: 'Game progress',
      paragraphs: [
        'We store your progress and your points and, for every attempt, the task, time, duration, result and browser identification.',
        'We need progress and points for the game (Art. 6(1)(b) GDPR). The log of attempts helps us find faults and improve tasks (Art. 6(1)(f) GDPR). Both are deleted with your account.',
      ],
    },
    {
      id: 'ai',
      title: 'Free answers and AI',
      paragraphs: [
        ...(info ? aiInUse.en(info) : []),
        'When an AI has graded an answer, we store the answer only as a hash. The grade, feedback and correction are kept for about 90 days at most, with no link to your account. They can repeat words from your answer.',
        'The grade only decides about points in the game. Please do not write personal details in your answers.',
        'The legal basis is Art. 6(1)(b) GDPR.',
      ],
    },
    {
      id: 'reports',
      title: 'Reporting a meme',
      paragraphs: [
        'When you report a meme, it is hidden at once and we review it. We store the reason, the date, your account number if you are signed in and, if you provide them, your message and your contact.',
        'We delete the contact as soon as the report is decided. The reason, date and message stay stored. If you delete your account, we also remove the account number, message and contact from your reports. The rest of the report stays, so that the decision can be understood later.',
        'The legal basis is Art. 6(1)(f) GDPR. Our legitimate interest is to respect the rights of others and to remove unsuitable content.',
      ],
    },
    ...(info?.email
      ? [
          {
            id: 'contact',
            title: 'Emailing us',
            paragraphs: [
              'If you send us an email, we process your address and the content to answer you. The email passes through Cloudflare and our email provider. Data can reach the USA in the process.',
              'We delete the correspondence once your request is settled and no law requires us to keep it. The legal basis is Art. 6(1)(f) GDPR. Our legitimate interest is to answer requests.',
            ],
          },
        ]
      : []),
    {
      id: 'browser',
      title: 'Storage in your browser',
      paragraphs: [
        'The app keeps the sign-in key, the chosen language and the setting for explanations in German in the local storage of your browser. This is necessary for the functions you ask for (Section 25(2) no. 2 of the German TDDDG). Signing out removes the sign-in key; you can delete everything else in your browser.',
        'Cloudflare can set technically necessary cookies to fend off attacks.',
      ],
    },
    {
      id: 'rights',
      title: 'Your rights',
      paragraphs: [
        `You have the right of access, rectification, erasure, restriction of processing and data portability (Art. 15 to 20 GDPR). ${info?.email ? `To use them, write to ${info.email}. ` : ''}You can delete your account yourself.`,
        'Right to object: you can object at any time, on grounds relating to your particular situation, to processing based on Art. 6(1)(f) GDPR (Art. 21 GDPR).',
        'You can complain to a data protection supervisory authority, for example where you live (Art. 77 GDPR).',
        'You do not have to give us any data. Without an account, not even a guest account, you cannot play, though. We make no automated decisions with legal effect.',
        'Last updated: December 2026',
      ],
    },
  ],

  uk: (info) => [
    {
      id: 'summary',
      title: 'Коротко',
      paragraphs: [
        'MemeUp не показує реклами, не використовує сервісів аналітики чи стеження і не продає даних. Сам застосунок не встановлює файлів cookie.',
        'Ти можеш грати без електронної адреси й будь-коли видалити обліковий запис на його сторінці.',
      ],
    },
    {
      id: 'visit',
      title: 'Відвідування сайту',
      paragraphs: [
        'Усі запити проходять через Cloudflare (Cloudflare, Inc., США). Cloudflare захищає сайт від атак і для цього обробляє твою IP-адресу, адресу відкритої сторінки та дані про браузер. Браузер також може надсилати Cloudflare звіти про невдалі з’єднання. При цьому дані можуть потрапляти до США. Cloudflare заявляє, що має сертифікацію за EU-US Data Privacy Framework, і додатково передбачає стандартні договірні положення ЄС.',
        ...(info
          ? [
              info.hostingProvider
                ? `Наш сервер розміщено в хостинг-провайдера: ${info.hostingProvider}.`
                : 'Наш сервер розміщено в хостинг-провайдера.',
            ]
          : []),
        'Наш вебсервер записує час, відкриту адресу, результат та ідентифікатор браузера, але не IP-адресу. Щоб обмежити зловживання, застосунок рахує запити за IP-адресою або обліковим записом. Ці лічильники лише недовго зберігаються в оперативній пам’яті. У рідкісних випадках технічні журнали помилок можуть містити електронну адресу або внутрішній номер облікового запису. Ми видаляємо їх, щойно вони більше не потрібні для пошуку помилки.',
        'Правова підстава: ст. 6(1)(f) GDPR. Наш законний інтерес полягає в безпечній і надійній роботі сайту.',
      ],
    },
    {
      id: 'account',
      title: 'Обліковий запис і таблиця лідерів',
      paragraphs: [
        'Якщо ти починаєш як гість, ми створюємо обліковий запис із випадковим номером, без імені та електронної адреси. Під час реєстрації ми зберігаємо твою електронну адресу, пароль у вигляді хешу (ніколи відкритим текстом) і, за бажанням, ім’я для показу.',
        'Таблиця лідерів показує іншим гравцям твоє ім’я для показу та бали. Без такого імені там буде псевдонім на зразок «Gast 4F2A». Електронну адресу ми там ніколи не показуємо.',
        'Вхід залишається чинним до 30 днів після останнього використання. Для цього ми зберігаємо хеш ключа входу. Ми також рахуємо неправильні введення пароля, щоб захистити твій обліковий запис від стороннього доступу.',
        'Ми зберігаємо ці дані, доки ти не видалиш обліковий запис. Гостьовий запис варто видалити до виходу, бо потім повернутися до нього не можна.',
        'Правова підстава: ст. 6(1)(b) GDPR (користування застосунком).',
      ],
    },
    {
      id: 'game',
      title: 'Ігровий прогрес',
      paragraphs: [
        'Ми зберігаємо твій прогрес і бали, а для кожної спроби — завдання, час, тривалість, результат та ідентифікатор браузера.',
        'Прогрес і бали потрібні для гри (ст. 6(1)(b) GDPR). Журнал спроб допомагає нам знаходити помилки й поліпшувати завдання (ст. 6(1)(f) GDPR). Усе це видаляється разом з обліковим записом.',
      ],
    },
    {
      id: 'ai',
      title: 'Вільні відповіді та ШІ',
      paragraphs: [
        ...(info ? aiInUse.uk(info) : []),
        'Якщо відповідь оцінив ШІ, саму відповідь ми зберігаємо лише у вигляді хешу. Оцінка, відгук і виправлення зберігаються щонайбільше близько 90 днів, без зв’язку з твоїм обліковим записом. Вони можуть повторювати слова з твоєї відповіді.',
        'Оцінка впливає лише на бали у грі. Будь ласка, не пиши у відповідях особистих даних.',
        'Правова підстава: ст. 6(1)(b) GDPR.',
      ],
    },
    {
      id: 'reports',
      title: 'Скарга на мем',
      paragraphs: [
        'Коли ти скаржишся на мем, його одразу приховують, а ми його перевіряємо. Ми зберігаємо причину, дату, номер твого облікового запису, якщо вхід виконано, а також повідомлення й контакт, якщо ти їх залишиш.',
        'Контакт ми видаляємо, щойно щодо скарги ухвалено рішення. Причина, дата й повідомлення залишаються. Якщо ти видалиш обліковий запис, ми приберемо з твоїх скарг і номер запису, повідомлення та контакт. Решта скарги залишається, щоб рішення можна було зрозуміти згодом.',
        'Правова підстава: ст. 6(1)(f) GDPR. Наш законний інтерес полягає в тому, щоб поважати права інших і прибирати неприйнятний вміст.',
      ],
    },
    ...(info?.email
      ? [
          {
            id: 'contact',
            title: 'Листи до нас',
            paragraphs: [
              'Якщо ти напишеш нам листа, ми обробимо твою адресу та зміст листа, щоб відповісти. Лист проходить через Cloudflare і нашого поштового провайдера. При цьому дані можуть потрапляти до США.',
              'Ми видаляємо листування, щойно твоє звернення вирішено й закон не вимагає його зберігати. Правова підстава: ст. 6(1)(f) GDPR. Наш законний інтерес полягає в тому, щоб відповідати на звернення.',
            ],
          },
        ]
      : []),
    {
      id: 'browser',
      title: 'Сховище у твоєму браузері',
      paragraphs: [
        'Застосунок зберігає в локальному сховищі браузера ключ входу, вибрану мову та налаштування пояснень німецькою. Це потрібно для функцій, якими ти користуєшся (§ 25 абз. 2 № 2 німецького закону TDDDG). Під час виходу ключ входу видаляється; решту можна видалити в браузері.',
        'Cloudflare може встановлювати технічно необхідні файли cookie для захисту від атак.',
      ],
    },
    {
      id: 'rights',
      title: 'Твої права',
      paragraphs: [
        `Ти маєш право на доступ до даних, їх виправлення, видалення, обмеження обробки та перенесення (ст. 15–20 GDPR). ${info?.email ? `Для цього напиши на ${info.email}. ` : ''}Обліковий запис можна видалити самостійно.`,
        'Право на заперечення: ти можеш будь-коли заперечити проти обробки на підставі ст. 6(1)(f) GDPR з причин, пов’язаних із твоєю особливою ситуацією (ст. 21 GDPR).',
        'Ти можеш подати скаргу до наглядового органу із захисту даних, наприклад за місцем проживання (ст. 77 GDPR).',
        'Надавати нам дані не обов’язково. Але без облікового запису, навіть гостьового, грати не можна. Автоматизованих рішень із правовими наслідками ми не ухвалюємо.',
        'Станом на грудень 2026 року',
      ],
    },
  ],
};

/** What really happens to a free answer here, depending on the configured services. */
const aiInUse: Record<Language, (info: LegalInfo) => string[]> = {
  de: ({ answerGradingHosts: hosts, tracingHost }) => [
    hosts.length
      ? `Frei geschriebene Antworten bewertet ein KI-Dienst. Dafür senden wir den Text deiner Antwort an: ${hosts.join(', ')}. Name, E-Mail-Adresse und Kontonummer senden wir nicht mit. Der Dienst kann Daten außerhalb der EU verarbeiten und nach seinen eigenen Regeln speichern.`
      : 'Die KI-Bewertung freier Antworten ist auf dieser Seite zurzeit ausgeschaltet. Deine Antworten gehen an keinen KI-Dienst.',
    ...(tracingHost
      ? [
          `Technische Angaben zu KI-Aufrufen (Modell, Textmenge, Dauer, Kosten) senden wir an Langfuse (${tracingHost}), ohne deine Antwort und ohne Verbindung zu deinem Konto.`,
        ]
      : []),
  ],
  en: ({ answerGradingHosts: hosts, tracingHost }) => [
    hosts.length
      ? `An AI service grades answers you write yourself. For this we send the text of your answer to: ${hosts.join(', ')}. We do not send your name, email address or account number. The service can process data outside the EU and store it under its own rules.`
      : 'AI grading of free answers is currently switched off on this site. Your answers go to no AI service.',
    ...(tracingHost
      ? [
          `We send technical data about AI calls (model, amount of text, duration, cost) to Langfuse (${tracingHost}), without your answer and with no link to your account.`,
        ]
      : []),
  ],
  uk: ({ answerGradingHosts: hosts, tracingHost }) => [
    hosts.length
      ? `Відповіді, які ти пишеш самостійно, оцінює сервіс ШІ. Для цього ми надсилаємо текст твоєї відповіді на: ${hosts.join(', ')}. Ім’я, електронну адресу та номер облікового запису ми не надсилаємо. Сервіс може обробляти дані за межами ЄС і зберігати їх за власними правилами.`
      : 'Оцінювання вільних відповідей за допомогою ШІ на цьому сайті зараз вимкнено. Твої відповіді не надсилаються жодному сервісу ШІ.',
    ...(tracingHost
      ? [
          `Технічні дані про виклики ШІ (модель, обсяг тексту, тривалість, вартість) ми надсилаємо до Langfuse (${tracingHost}), без твоєї відповіді та без зв’язку з обліковим записом.`,
        ]
      : []),
  ],
};
