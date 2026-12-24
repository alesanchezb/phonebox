'use strict';
// PhoneBox interface translations for joining an online meeting from Agenda and Next up, and for a Calendar widget
// that shows events. See docs/DEVELOPMENT.md for the locale checks.
// Loads after locale-zz-night.js and uses its deep merge (check-release.py parses the literal below).
window.PhoneBoxLocaleData = Object.assign(pbNightMerge(window.PhoneBoxLocaleData || {}, {
  "en": {
    "strings": {
      "w.join": "Join",
      "w.joinNamed": "Join {title}",
      "w.joinOpening": "Opening the meeting on the PC…",
      "w.joinFailed": "Could not open the meeting",
      "w.calOutside": "Events this far from today are not read"
    }
  },
  "tr": {
    "strings": {
      "w.join": "Katıl",
      "w.joinNamed": "Katıl: {title}",
      "w.joinOpening": "Toplantı bilgisayarda açılıyor…",
      "w.joinFailed": "Toplantı açılamadı",
      "w.calOutside": "Bugüne bu kadar uzak etkinlikler okunmuyor"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "Çevrim içi toplantılar için Katıl düğmesi (bir dokunuş toplantıyı bilgisayarın tarayıcısında açar)",
      "Show events: a dot for each one; a tap on a day lists them": "Etkinlikleri göster: her biri için bir nokta; bir güne dokununca listelenirler"
    }
  },
  "de": {
    "strings": {
      "w.join": "Beitreten",
      "w.joinNamed": "{title} beitreten",
      "w.joinOpening": "Das Meeting wird am PC geöffnet…",
      "w.joinFailed": "Das Meeting konnte nicht geöffnet werden",
      "w.calOutside": "Termine so weit von heute entfernt werden nicht gelesen"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "Schaltfläche zum Beitreten für Online-Meetings (ein Tippen öffnet das Meeting im Browser des Computers)",
      "Show events: a dot for each one; a tap on a day lists them": "Termine anzeigen: ein Punkt für jeden; ein Tippen auf einen Tag listet sie auf"
    }
  },
  "fr": {
    "strings": {
      "w.join": "Rejoindre",
      "w.joinNamed": "Rejoindre {title}",
      "w.joinOpening": "Ouverture de la réunion sur le PC…",
      "w.joinFailed": "Impossible d'ouvrir la réunion",
      "w.calOutside": "Les événements aussi éloignés d'aujourd'hui ne sont pas lus"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "Bouton Rejoindre pour les réunions en ligne (un toucher ouvre la réunion dans le navigateur de l'ordinateur)",
      "Show events: a dot for each one; a tap on a day lists them": "Afficher les événements : un point pour chacun ; un toucher sur un jour en donne la liste"
    }
  },
  "es": {
    "strings": {
      "w.join": "Unirse",
      "w.joinNamed": "Unirse a {title}",
      "w.joinOpening": "Abriendo la reunión en el PC…",
      "w.joinFailed": "No se pudo abrir la reunión",
      "w.calOutside": "Los eventos tan alejados de hoy no se leen"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "Botón Unirse para las reuniones en línea (un toque abre la reunión en el navegador del ordenador)",
      "Show events: a dot for each one; a tap on a day lists them": "Mostrar los eventos: un punto por cada uno; un toque en un día los muestra en una lista"
    }
  },
  "it": {
    "strings": {
      "w.join": "Partecipa",
      "w.joinNamed": "Partecipa a {title}",
      "w.joinOpening": "Apertura della riunione sul PC…",
      "w.joinFailed": "Impossibile aprire la riunione",
      "w.calOutside": "Gli eventi così lontani da oggi non vengono letti"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "Pulsante Partecipa per le riunioni online (un tocco apre la riunione nel browser del computer)",
      "Show events: a dot for each one; a tap on a day lists them": "Mostra gli eventi: un punto per ciascuno; un tocco su un giorno li elenca"
    }
  },
  "pt": {
    "strings": {
      "w.join": "Aderir",
      "w.joinNamed": "Aderir a {title}",
      "w.joinOpening": "A abrir a reunião no PC…",
      "w.joinFailed": "Não foi possível abrir a reunião",
      "w.calOutside": "Os eventos tão distantes de hoje não são lidos"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "Botão Aderir para reuniões online (um toque abre a reunião no navegador do computador)",
      "Show events: a dot for each one; a tap on a day lists them": "Mostrar os eventos: um ponto por cada um; um toque num dia mostra a lista"
    }
  },
  "pt-BR": {
    "strings": {
      "w.join": "Entrar",
      "w.joinNamed": "Entrar em {title}",
      "w.joinOpening": "Abrindo a reunião no PC…",
      "w.joinFailed": "Não foi possível abrir a reunião",
      "w.calOutside": "Eventos tão distantes de hoje não são lidos"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "Botão Entrar para reuniões on-line (um toque abre a reunião no navegador do computador)",
      "Show events: a dot for each one; a tap on a day lists them": "Mostrar os eventos: um ponto para cada um; um toque em um dia mostra a lista"
    }
  },
  "nl": {
    "strings": {
      "w.join": "Deelnemen",
      "w.joinNamed": "Deelnemen aan {title}",
      "w.joinOpening": "De vergadering wordt geopend op de pc…",
      "w.joinFailed": "Kon de vergadering niet openen",
      "w.calOutside": "Afspraken zo ver van vandaag worden niet gelezen"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "Knop Deelnemen voor onlinevergaderingen (een tik opent de vergadering in de browser van de computer)",
      "Show events: a dot for each one; a tap on a day lists them": "Afspraken tonen: een stip voor elke afspraak; een tik op een dag toont de lijst"
    }
  },
  "pl": {
    "strings": {
      "w.join": "Dołącz",
      "w.joinNamed": "Dołącz: {title}",
      "w.joinOpening": "Otwieranie spotkania na komputerze…",
      "w.joinFailed": "Nie udało się otworzyć spotkania",
      "w.calOutside": "Wydarzenia tak odległe od dzisiaj nie są odczytywane"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "Przycisk Dołącz dla spotkań online (dotknięcie otwiera spotkanie w przeglądarce komputera)",
      "Show events: a dot for each one; a tap on a day lists them": "Pokazuj wydarzenia: kropka dla każdego; dotknięcie dnia wyświetla ich listę"
    }
  },
  "ru": {
    "strings": {
      "w.join": "Войти",
      "w.joinNamed": "Войти: {title}",
      "w.joinOpening": "Встреча открывается на ПК…",
      "w.joinFailed": "Не удалось открыть встречу",
      "w.calOutside": "События так далеко от сегодняшнего дня не читаются"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "Кнопка «Войти» для онлайн-встреч (касание открывает встречу в браузере компьютера)",
      "Show events: a dot for each one; a tap on a day lists them": "Показывать события: точка для каждого; касание дня открывает их список"
    }
  },
  "uk": {
    "strings": {
      "w.join": "Приєднатися",
      "w.joinNamed": "Приєднатися: {title}",
      "w.joinOpening": "Зустріч відкривається на ПК…",
      "w.joinFailed": "Не вдалося відкрити зустріч",
      "w.calOutside": "Події так далеко від сьогодні не зчитуються"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "Кнопка «Приєднатися» для онлайн-зустрічей (дотик відкриває зустріч у браузері комп'ютера)",
      "Show events: a dot for each one; a tap on a day lists them": "Показувати події: крапка для кожної; дотик до дня відкриває їхній список"
    }
  },
  "cs": {
    "strings": {
      "w.join": "Připojit se",
      "w.joinNamed": "Připojit se: {title}",
      "w.joinOpening": "Schůzka se otevírá na PC…",
      "w.joinFailed": "Schůzku se nepodařilo otevřít",
      "w.calOutside": "Události takto vzdálené od dneška se nečtou"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "Tlačítko Připojit se pro online schůzky (klepnutí otevře schůzku v prohlížeči počítače)",
      "Show events: a dot for each one; a tap on a day lists them": "Zobrazit události: tečka za každou; klepnutí na den vypíše jejich seznam"
    }
  },
  "ro": {
    "strings": {
      "w.join": "Participă",
      "w.joinNamed": "Participă la {title}",
      "w.joinOpening": "Se deschide întâlnirea pe PC…",
      "w.joinFailed": "Întâlnirea nu a putut fi deschisă",
      "w.calOutside": "Evenimentele atât de îndepărtate de azi nu sunt citite"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "Buton Participă pentru întâlnirile online (o atingere deschide întâlnirea în browserul computerului)",
      "Show events: a dot for each one; a tap on a day lists them": "Afișează evenimentele: un punct pentru fiecare; o atingere pe o zi arată lista lor"
    }
  },
  "el": {
    "strings": {
      "w.join": "Συμμετοχή",
      "w.joinNamed": "Συμμετοχή: {title}",
      "w.joinOpening": "Άνοιγμα της σύσκεψης στον υπολογιστή…",
      "w.joinFailed": "Δεν ήταν δυνατό το άνοιγμα της σύσκεψης",
      "w.calOutside": "Τα συμβάντα τόσο μακριά από σήμερα δεν διαβάζονται"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "Κουμπί συμμετοχής για διαδικτυακές συσκέψεις (ένα πάτημα ανοίγει τη σύσκεψη στον περιηγητή του υπολογιστή)",
      "Show events: a dot for each one; a tap on a day lists them": "Εμφάνιση συμβάντων: μία κουκκίδα για το καθένα· ένα πάτημα σε μια ημέρα δείχνει τη λίστα τους"
    }
  },
  "vi": {
    "strings": {
      "w.join": "Tham gia",
      "w.joinNamed": "Tham gia {title}",
      "w.joinOpening": "Đang mở cuộc họp trên máy tính…",
      "w.joinFailed": "Không mở được cuộc họp",
      "w.calOutside": "Các sự kiện cách hôm nay xa như vậy không được đọc"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "Nút Tham gia cho cuộc họp trực tuyến (chạm để mở cuộc họp trong trình duyệt của máy tính)",
      "Show events: a dot for each one; a tap on a day lists them": "Hiện sự kiện: mỗi sự kiện một dấu chấm; chạm vào một ngày để xem danh sách"
    }
  },
  "id": {
    "strings": {
      "w.join": "Gabung",
      "w.joinNamed": "Gabung {title}",
      "w.joinOpening": "Membuka rapat di PC…",
      "w.joinFailed": "Rapat tidak dapat dibuka",
      "w.calOutside": "Acara sejauh ini dari hari ini tidak dibaca"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "Tombol Gabung untuk rapat daring (ketuk untuk membuka rapat di peramban komputer)",
      "Show events: a dot for each one; a tap on a day lists them": "Tampilkan acara: satu titik untuk setiap acara; ketuk sebuah hari untuk melihat daftarnya"
    }
  },
  "th": {
    "strings": {
      "w.join": "เข้าร่วม",
      "w.joinNamed": "เข้าร่วม {title}",
      "w.joinOpening": "กำลังเปิดการประชุมบนพีซี…",
      "w.joinFailed": "เปิดการประชุมไม่ได้",
      "w.calOutside": "ระบบไม่อ่านกิจกรรมที่ห่างจากวันนี้มากขนาดนี้"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "ปุ่มเข้าร่วมสำหรับการประชุมออนไลน์ (แตะเพื่อเปิดการประชุมในเบราว์เซอร์ของคอมพิวเตอร์)",
      "Show events: a dot for each one; a tap on a day lists them": "แสดงกิจกรรม: หนึ่งจุดต่อหนึ่งกิจกรรม แตะที่วันเพื่อดูรายการ"
    }
  },
  "hi": {
    "strings": {
      "w.join": "शामिल हों",
      "w.joinNamed": "{title} में शामिल हों",
      "w.joinOpening": "मीटिंग PC पर खुल रही है…",
      "w.joinFailed": "मीटिंग नहीं खुल सकी",
      "w.calOutside": "आज से इतनी दूर के इवेंट नहीं पढ़े जाते"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "ऑनलाइन मीटिंग के लिए शामिल होने का बटन (टैप करने पर मीटिंग कंप्यूटर के ब्राउज़र में खुलती है)",
      "Show events: a dot for each one; a tap on a day lists them": "इवेंट दिखाएँ: हर इवेंट के लिए एक बिंदु; किसी दिन पर टैप करने से उनकी सूची दिखती है"
    }
  },
  "ja": {
    "strings": {
      "w.join": "参加",
      "w.joinNamed": "{title} に参加",
      "w.joinOpening": "PC で会議を開いています…",
      "w.joinFailed": "会議を開けませんでした",
      "w.calOutside": "今日からこれほど離れた予定は読み取られません"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "オンライン会議の参加ボタン（タップするとコンピューターのブラウザーで会議を開きます）",
      "Show events: a dot for each one; a tap on a day lists them": "予定を表示：予定ごとに点を表示し、日付をタップすると一覧を表示します"
    }
  },
  "ko": {
    "strings": {
      "w.join": "참가",
      "w.joinNamed": "{title} 참가",
      "w.joinOpening": "PC에서 회의를 여는 중…",
      "w.joinFailed": "회의를 열 수 없습니다",
      "w.calOutside": "오늘에서 이만큼 떨어진 일정은 읽지 않습니다"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "온라인 회의 참가 버튼 (탭하면 컴퓨터 브라우저에서 회의가 열림)",
      "Show events: a dot for each one; a tap on a day lists them": "일정 표시: 일정마다 점 하나, 날짜를 탭하면 목록 표시"
    }
  },
  "zh": {
    "strings": {
      "w.join": "加入",
      "w.joinNamed": "加入 {title}",
      "w.joinOpening": "正在电脑上打开会议…",
      "w.joinFailed": "无法打开会议",
      "w.calOutside": "离今天这么远的日程不会读取"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "在线会议的加入按钮（轻触即在电脑的浏览器中打开会议）",
      "Show events: a dot for each one; a tap on a day lists them": "显示日程：每个日程一个圆点；轻触某一天可查看列表"
    }
  },
  "zh-Hant": {
    "strings": {
      "w.join": "加入",
      "w.joinNamed": "加入 {title}",
      "w.joinOpening": "正在電腦上開啟會議…",
      "w.joinFailed": "無法開啟會議",
      "w.calOutside": "離今天這麼遠的活動不會讀取"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "線上會議的加入按鈕（輕觸即在電腦的瀏覽器中開啟會議）",
      "Show events: a dot for each one; a tap on a day lists them": "顯示活動：每個活動一個圓點；輕觸某一天可查看清單"
    }
  },
  "ar": {
    "strings": {
      "w.join": "انضمام",
      "w.joinNamed": "انضمام إلى {title}",
      "w.joinOpening": "جارٍ فتح الاجتماع على الكمبيوتر…",
      "w.joinFailed": "تعذّر فتح الاجتماع",
      "w.calOutside": "لا تُقرأ الأحداث البعيدة عن اليوم إلى هذا الحد"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "زر انضمام للاجتماعات عبر الإنترنت (لمسة تفتح الاجتماع في متصفح الكمبيوتر)",
      "Show events: a dot for each one; a tap on a day lists them": "إظهار الأحداث: نقطة لكل حدث، ولمسة على يوم تعرض قائمتها"
    }
  },
  "fa": {
    "strings": {
      "w.join": "پیوستن",
      "w.joinNamed": "پیوستن به {title}",
      "w.joinOpening": "در حال باز کردن جلسه روی رایانه…",
      "w.joinFailed": "جلسه باز نشد",
      "w.calOutside": "رویدادهای این‌قدر دور از امروز خوانده نمی‌شوند"
    },
    "catalog": {
      "Join button for online meetings (a tap opens the meeting in the computer's browser)": "دکمهٔ پیوستن برای جلسه‌های آنلاین (با ضربه، جلسه در مرورگر رایانه باز می‌شود)",
      "Show events: a dot for each one; a tap on a day lists them": "نمایش رویدادها: یک نقطه برای هر رویداد؛ ضربه روی یک روز فهرست آن‌ها را نشان می‌دهد"
    }
  }
}));
