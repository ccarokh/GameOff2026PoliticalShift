using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization.Tables;

/**
 * Writes the texts of the HUD (ElectionHud, BoothHud, the tool slot bar) into the
 * string table collection "Hud": English (main language) and German. Creates the
 * collection if it is missing and overwrites the entries listed here; entries added
 * by hand in the table stay as they are.
 *
 * Menu: Political Shift > Localization > Update HUD Texts.
 * Rich text (<b>, <color>) and {0} placeholders are part of the texts. Only the
 * channel logo "CTV 24" is not in here - it is the same in every language.
 */
public static class HudLocalization
{
    private const string TablesFolder = "Assets/Localization/Tables";

    private static readonly string[,] Entries =
    {
        // key, English, German
        { "tag_live", "LIVE", "LIVE" },
        { "tag_breaking", "BREAKING", "EILMELDUNG" },

        { "msg_closes_soon", "Polling station closes in one hour – at {0}", "Wahllokal schließt in einer Stunde – um {0}" },
        { "msg_polls_closed", "Polling station closed – the booths take no more votes", "Wahllokal geschlossen – die Kabinen nehmen keine Stimmen mehr an" },
        { "msg_polls_reopened", "Polling station open again – booths open until {0}", "Wahllokal wieder geöffnet – Kabinen offen bis {0}" },
        { "msg_voting_hours", "Polling station now open until {0}", "Wahllokal hat jetzt bis {0} geöffnet" },
        { "msg_counting_open", "Counting centre open until {0}", "Zählzentrum geöffnet bis {0}" },
        { "msg_counting_open_overlap", "Counting centre open until {0} – polling station still open", "Zählzentrum geöffnet bis {0} – Wahllokal hat noch offen" },
        { "msg_counting_hours", "Counting centre now open until {0}", "Zählzentrum hat jetzt bis {0} geöffnet" },
        { "msg_election_over", "Election over – the final result is in", "Wahl beendet – das Endergebnis steht fest" },
        { "msg_seen", "You were seen – change clothes before the next booth (management office)", "Du wurdest gesehen – vor der nächsten Kabine umziehen (Verwaltung)" },
        { "msg_seen_no_outfits", "You were seen – no outfits left", "Du wurdest gesehen – keine Kostüme mehr übrig" },
        { "msg_caught", "Caught – ballot box seized, no vote counts. Change clothes before the next booth (management office)", "Erwischt – Urne beschlagnahmt, keine Stimme zählt. Vor der nächsten Kabine umziehen (Verwaltung)" },
        { "msg_caught_no_outfits", "Caught – ballot box seized, no vote counts. No outfits left", "Erwischt – Urne beschlagnahmt, keine Stimme zählt. Keine Kostüme mehr übrig" },
        { "msg_knocked_out", "Knocked out – you lost an hour, it is now {0}", "K.o. – eine Stunde verloren, es ist jetzt {0}" },
        { "GuardChasesYou", "The guard is after you", "Der Wachmann ist hinter dir her" },
        { "cola_red", "Red Cola", "Rote Cola" },
        { "cola_blue", "Blue Cola", "Blaue Cola" },
        { "cola_buy", "{0} – {1}", "{0} – {1}" },
        { "cola_too_poor", "Not enough money for a can", "Zu wenig Geld für eine Dose" },
        { "cola_take", "Take the can", "Dose herausnehmen" },
        { "cola_take_first", "Take the can out first", "Erst die Dose herausnehmen" },
        { "cola_line", "{0}: {1} – {2}", "{0}: {1} – {2}" },
        { "cola_effect_speedboost", "Speed boost", "Tempo-Schub" },
        { "cola_effect_unnoticed", "Unnoticed", "Unauffällig" },
        { "cola_effect_slowmotion", "Slow motion", "Zeitlupe" },
        { "cola_effect_hiccups", "Hiccups", "Schluckauf" },
        { "cola_effect_sugarcrash", "Sugar crash", "Zuckercrash" },
        { "cola_effect_spiked", "Spiked", "Mit Schuss" },
        { "microwave_put", "Put the egg in the microwave", "Ei in die Mikrowelle legen" },
        { "microwave_get_egg", "Get an egg from the management office", "Hol ein Ei aus der Verwaltung" },
        { "microwave_busy", "Not now – it isn't clean yet", "Nicht jetzt – sie ist noch nicht sauber" },
        { "microwave_not_now", "Not tonight – the supervisor sits right here", "Nicht heute Nacht – der Aufseher sitzt direkt daneben" },
        { "msg_tasered", "The guard tasered you – you lost an hour, it is now {0}", "Der Wachmann hat dich getasert – eine Stunde verloren, es ist jetzt {0}" },
        { "msg_weapon_taken_hammer", "The guard took your hammer – you get it back tomorrow", "Die Wache hat dir den Hammer abgenommen – morgen bekommst du ihn wieder" },
        { "msg_weapon_taken_water", "The guard took your water pistol – you get it back tomorrow", "Die Wache hat dir die Wasserpistole abgenommen – morgen bekommst du sie wieder" },
        { "msg_weapon_taken_blaster", "The guard took your blaster – you get it back tomorrow", "Die Wache hat dir den Blaster abgenommen – morgen bekommst du ihn wieder" },

        { "head_polls_open", "Polling station opens – the queue reaches the parking lot", "Wahllokal öffnet – die Schlange reicht bis zum Parkplatz" },
        { "head_voting_extended", "Polling station extended – officials cite high turnout", "Wahllokal verlängert – Behörde verweist auf hohen Andrang" },
        { "head_caught", "Voter caught in booth – officials seize {0} ballots", "Wähler in Kabine erwischt – Behörde beschlagnahmt {0} Stimmzettel" },
        { "head_suspicious", "Suspicious person leaves booth {0} – described as conspicuously inconspicuous", "Verdächtige Person verlässt Kabine {0} – Beschreibung: auffällig unauffällig" },
        { "head_costume", "Unknown person with moustache enters polling station", "Unbekannte Person mit Schnurrbart betritt das Wahllokal" },
        { "head_wake_up", "Person wakes up in management office – remembers nothing", "Person in der Verwaltung aufgewacht – erinnert sich an nichts" },

        { "projection_title", "PROJECTION · {0}", "HOCHRECHNUNG · {0}" },
        { "polls_closed_title", "POLLS CLOSED · {0}", "WAHLLOKAL ZU · {0}" },
        { "final_title", "FINAL RESULT · {0}", "ENDERGEBNIS · {0}" },
        { "election_desk", "ELECTION DESK", "WAHLSTUDIO" },
        { "party_red", "RED PARTY", "PARTEI ROT" },
        { "party_blue", "BLUE PARTY", "PARTEI BLAU" },
        // The duels' party colours (#3512, DuelCandidate.PartyKey): Fritz and Mutti black, the bear yellow.
        { "party_black", "BLACK PARTY", "PARTEI SCHWARZ" },
        { "party_yellow", "YELLOW PARTY", "PARTEI GELB" },
        // Zlaude orange, ChatGBT green (#3683).
        { "party_orange", "ORANGE PARTY", "PARTEI ORANGE" },
        { "party_green", "GREEN PARTY", "PARTEI GRÜN" },
        { "projection_votes", "{0} : {1} votes", "{0} : {1} Stimmen" },
        { "lead_opponent", "Opponent ahead +{0}", "Gegner vorn +{0}" },
        { "lead_you", "You lead +{0}", "Du führst +{0}" },
        { "lead_tied", "Tied", "Gleichstand" },

        { "fund_label", "CAMPAIGN FUND", "SPENDENKONTO" },
        { "fund_debt", "DEBT", "SCHULDEN" },

        // The score bug (#3542): short labels, because the numbers beside them do the talking.
        { "score_lead", "LEAD", "VORSPRUNG" },
        // Behind or level the first row says how many votes are missing (#3620).
        { "score_need", "NEEDED TO WIN", "ZUM SIEG FEHLEN" },
        { "score_suspicion", "SUSPICION", "MISSTRAUEN" },
        { "score_money", "FUNDS", "KASSE" },
        { "score_boxes", "BOXES OPEN", "URNEN OFFEN" },
        { "money", "€{0}", "{0} €" },

        { "disguise_unrecognized", "UNRECOGNIZED", "UNERKANNT" },
        { "disguise_change", "RECOGNIZED – CHANGE CLOTHES", "ERKANNT – UMZIEHEN" },
        { "disguise_no_outfits", "RECOGNIZED – NO OUTFITS LEFT", "ERKANNT – KEINE KOSTÜME" },

        { "now_label", "NOW", "JETZT" },
        { "now_over", "ELECTION OVER", "WAHL BEENDET" },
        { "now_voting_until", "VOTING UNTIL {0}", "WAHL BIS {0}" },
        { "now_voting_from", "VOTING FROM {0}", "WAHL AB {0}" },
        { "now_counting_until", "COUNTING UNTIL {0}", "AUSZÄHLUNG BIS {0}" },
        { "now_counting_from", "COUNTING FROM {0}", "AUSZÄHLUNG AB {0}" },

        { "ticker_label", "TICKER", "TICKER" },
        { "tool_fists", "FISTS", "FÄUSTE" },
        { "tool_bat", "HAMMER", "HAMMER" },
        { "tool_watergun", "WATER PISTOL", "WASSERPISTOLE" },
        { "watergun_empty", "Tank empty – refill at the water cooler", "Tank leer – am Wasserspender auffüllen" },
        { "watergun_refilled", "Tank full", "Tank voll" },
        { "tool_dartblaster", "FOAM BLASTER", "SCHAUMBLASTER" },
        { "dartblaster_empty", "Magazine empty – [R] to reload", "Magazin leer – [R] nachladen" },
        { "dartblaster_reloading", "Reloading …", "Lädt nach …" },
        { "dartblaster_taken", "Blaster taken – you get it back tomorrow", "Blaster eingezogen – morgen gibt es ihn zurück" },

        { "booth_you", "YOUR BOOTH", "DEINE KABINE" },
        { "booth_poll_worker", "POLL WORKER", "WAHLHELFER" },
        { "booth_until_inspection", "SEC. UNTIL INSPECTION", "SEK. BIS ZUR KONTROLLE" },
        { "booth_in_box", "IN THE BALLOT BOX", "IN DER URNE" },
        { "booth_only_counts", "Only counts if you get out in time", "Zählt erst, wenn du rechtzeitig rauskommst" },
        { "booth_for", "for {0}", "für {0}" },
        { "booth_for_count", "{0} for {1}", "{0} für {1}" },
        { "booth_invalid", "{0} invalid", "{0} ungültig" },
        { "step_take", "TAKE BALLOT", "ZETTEL NEHMEN" },
        { "step_mark", "MARK", "ANKREUZEN" },
        { "step_stamp", "STAMP", "STEMPELN" },
        { "step_fold", "FOLD", "FALTEN" },
        { "step_insert", "INTO THE BOX", "IN DIE URNE" },
        { "booth_exit", "GET OUT & GET COUNTED", "RAUS & ZÄHLEN LASSEN" },
        { "booth_exit_now", "GET OUT NOW", "SOFORT RAUS" },
        { "booth_exit_sub", "{0} in the box · {1}", "{0} in der Urne · {1}" },
        { "booth_exit_empty", "ballot box still empty", "Urne noch leer" },
        { "booth_key_leave", "SPACE", "LEERTASTE" },
        { "booth_shout", "GET OUT NOW!", "JETZT RAUS!" },
        { "booth_shout_sub", "{0} – or the ballot box gets seized", "{0} – sonst wird die Urne beschlagnahmt" },

        { "intro_title", "HOW TO VOTE", "SO WÄHLST DU" },
        { "intro_1", "Mark <color=#C8322A>one party</color> and put the ballot in the box.", "<color=#C8322A>Eine Partei</color> ankreuzen und den Zettel in die Urne." },
        { "intro_2", "<color=#C8322A>Get out with {0}</color> before the poll worker comes.", "<color=#C8322A>Mit {0} raus</color>, bevor der Wahlhelfer kommt." },
        { "intro_continue", "Hold the left mouse button", "Linke Maustaste halten" },

        { "result_counted", "COUNTED", "GEZÄHLT" },
        { "result_caught", "CAUGHT", "ERWISCHT" },
        { "result_counted_text", "{0} for {1}", "{0} für {1}" },
        { "result_empty", "Out empty-handed – nothing won, nothing lost", "Leer raus – nichts gewonnen, nichts verloren" },
        { "result_caught_text", "Ballot box seized – {0} ballots do not count · {1}", "Urne beschlagnahmt – {0} Zettel zählen nicht · {1}" },

        { "joke_01", "Turnout among capsules hits record high – experts unsure whether capsules can even vote", "Wahlbeteiligung bei Kapseln auf Rekordhoch – Experten rätseln, ob Kapseln überhaupt wahlberechtigt sind" },
        { "joke_02", "Vending machine at polling station declines to comment", "Getränkeautomat im Wahllokal verweigert jede Aussage" },
        { "joke_03", "The Don promises every vote counts – some of them twice", "The Don verspricht: Jede Stimme zählt – manche sogar doppelt" },
        { "joke_04", "Tired Joey back on the campaign trail after afternoon nap", "Tired Joey nach Mittagsschlaf wieder voll im Wahlkampf" },
        { "joke_05", "Poll workers report: pens on chains still fully accounted for", "Wahlhelfer melden: Kugelschreiber an der Kette weiterhin vollzählig" },
        { "joke_06", "Study: nine out of ten ballots prefer to be folded", "Studie: Neun von zehn Wahlzetteln möchten lieber gefaltet werden" },
        { "joke_07", "Costume rental shop reports 300 percent sales boost", "Kostümverleih meldet Umsatzplus von 300 Prozent" },
        { "joke_08", "Weather: partly cloudy, neon lights inside the polling station", "Wetter: heiter bis wolkig, im Wahllokal weiterhin Neonlicht" },
        { "joke_09", "Ballot box says it feels unusually full today", "Wahlurne fühlt sich nach eigenen Angaben heute ungewöhnlich voll" },
        { "joke_10", "Election observers observe election observers observing", "Wahlbeobachter beobachten Wahlbeobachter beim Beobachten" },
        { "joke_11", "Queue at polling station: capsules keep strictly to the left wall", "Schlange am Wahllokal: Kapseln stehen ausnahmslos links an der Wand" },
        { "joke_12", "Ministry denies existence of its own management office", "Ministerium dementiert Existenz der eigenen Verwaltung" },
        { "joke_13", "Counting centre hiring temps with eraser experience", "Zählzentrum sucht Aushilfen mit Radiergummi-Erfahrung" },
        { "joke_14", "New poll: polls more popular than elections", "Neue Umfrage: Umfragen beliebter als Wahlen" },
        { "joke_15", "Management office mirror shows voters it has never seen before", "Spiegel in der Verwaltung zeigt Wähler, die er noch nie gesehen hat" },
        { "joke_16", "The Don ready to accept the result in advance – as long as it is the right one", "The Don will das Ergebnis vorab anerkennen – sofern es stimmt" },
        { "joke_17", "Tired Joey mistakes voting booth for changing room – campaign calls it tradition", "Tired Joey verwechselt Wahlkabine mit Umkleide – Team spricht von Tradition" },
        { "joke_18", "Ink pad shortage: officials stamp with their thumbs for now", "Stempelkissen-Engpass: Behörde stempelt vorerst mit dem Daumen" },
        { "joke_19", "Sports: poll workers win relay in competitive ballot folding", "Sport: Wahlhelfer gewinnen Staffel im Stimmzettel-Falten" },
        { "joke_20", "Projection projected: projection rising", "Hochrechnung hochgerechnet: Hochrechnung steigt" },
        { "joke_21", "Man wearing suspiciously many hats asks for discretion", "Mann mit auffällig vielen Hüten bittet um Diskretion" },
        { "joke_22", "Squeaky hammer rental opens next to polling station – owner calls it a coincidence", "Quietschehammer-Verleih neben dem Wahllokal – Betreiber spricht von Zufall" },
        { "head_foam_battle", "Foam dart battle breaks out in the polling station – supervisor collects the toys", "Schaumpfeil-Schlacht im Wahllokal – Wahlaufseher sammelt das Spielzeug ein" },
        { "joke_23", "Voter with bump on head: \"I just tripped. Three times.\"", "Wähler mit Beule am Kopf: „Ich bin nur gestolpert, dreimal“" },
        { "joke_24", "Postal votes return to sender – post office celebrates record speed", "Briefwahl-Unterlagen erreichen Absender – Post spricht von Rekordtempo" },
        { "joke_25", "CTV 24 projects a winner before the polls open, apologises, projects him again", "CTV 24 rechnet einen Sieger hoch, bevor das Wahllokal öffnet, entschuldigt sich und rechnet ihn wieder hoch" },

        // Duels (#3512): the side the player rigs the day for (shift screen, whiteboard).
        { "shift_rig_for", "YOU RIG IT FOR {0}", "DU MANIPULIERST FÜR {0}" },
        { "board_you", "YOU RIG IT FOR", "DU MANIPULIERST FÜR" },
        { "board_them", "AGAINST", "GEGEN" },

        // Duels (#3512): the names of the cans, after their colour (vending machine button, HUD line).
        { "cola_black", "Black Cola", "Schwarze Cola" },
        { "cola_yellow", "Yellow Cola", "Gelbe Cola" },
        { "cola_orange", "Orange Cola", "Orange Cola" },
        { "cola_green", "Green Cola", "Grüne Cola" },

        // Duels (#3512): poster lines - the slogan under the portrait, the claim in the foot banner.
        // The Don vs Tired Joey keeps poster_slogan_red ... poster_claim_blue.
        { "duel_rocket_red_slogan", "MY BUTTON IS BIGGER", "MEIN KNOPF IST GRÖSSER" },
        { "duel_rocket_red_claim", "MAKE THE QUEUE GREAT AGAIN", "MACHT DIE SCHLANGE WIEDER GROSS" },
        { "duel_rocket_blue_slogan", "MY BUTTON IS ON MY DESK", "MEIN KNOPF LIEGT AUF MEINEM SCHREIBTISCH" },
        { "duel_rocket_blue_claim", "ONE NAME. NO QUESTIONS.", "EIN NAME. KEINE FRAGEN." },
        { "duel_olaf_red_slogan", "I DO NOT RECALL THIS POSTER", "AN DIESES PLAKAT ERINNERE ICH MICH NICHT" },
        { "duel_olaf_red_claim", "RESPECT FOR YOU. WHOEVER YOU ARE.", "RESPEKT FÜR DICH. WER DU AUCH BIST." },
        { "duel_olaf_blue_slogan", "PAST RESULTS ARE NO INDICATION OF FUTURE RESULTS", "VERGANGENE ERGEBNISSE SIND KEIN INDIKATOR FÜR KÜNFTIGE" },
        { "duel_olaf_blue_claim", "SAFE. SOLID. DIVERSIFIED.", "SICHER. SOLIDE. DIVERSIFIZIERT." },
        { "duel_mutti_red_slogan", "YOU KNOW ME", "SIE KENNEN MICH" },
        { "duel_mutti_red_claim", "A STEADY HAND. BOTH OF THEM.", "EINE RUHIGE HAND. BEIDE." },
        { "duel_mutti_blue_slogan", "PAST RESULTS ARE NO INDICATION OF FUTURE RESULTS", "VERGANGENE ERGEBNISSE SIND KEIN INDIKATOR FÜR KÜNFTIGE" },
        { "duel_mutti_blue_claim", "NOW IT IS MY TURN", "JETZT BIN ICH DRAN" },
        { "duel_vlad_red_slogan", "YOUR SIGNATURE WAS CHECKED", "DEINE UNTERSCHRIFT WURDE GEPRÜFT" },
        { "duel_vlad_red_claim", "ONE CHOICE. BOTH TIMES.", "EINE WAHL. BEIDE MALE." },
        { "duel_vlad_blue_slogan", "YOUR SIGNATURE WAS CHECKED", "DEINE UNTERSCHRIFT WURDE GEPRÜFT" },
        { "duel_vlad_blue_claim", "STABILITY. SINCE 1999.", "STABILITÄT. SEIT 1999." },
        { "duel_pong_red_slogan", "TWO VOTES AGAINST, BOTH RECOUNTED", "ZWEI GEGENSTIMMEN, BEIDE NACHGEZÄHLT" },
        { "duel_pong_red_claim", "ANY RESEMBLANCE IS PROHIBITED", "JEDE ÄHNLICHKEIT IST VERBOTEN" },
        { "duel_pong_blue_slogan", "NOT AVAILABLE IN YOUR REGION", "IN DEINER REGION NICHT VERFÜGBAR" },
        { "duel_pong_blue_claim", "MORE HONEY FOR EVERYONE", "MEHR HONIG FÜR ALLE" },
        { "duel_donvlad_red_slogan", "NOBODY COUNTS BIGGER", "NIEMAND ZÄHLT GRÖSSER" },
        { "duel_donvlad_red_claim", "THE BIGGEST POLLING STATION EVER", "DAS GRÖSSTE WAHLLOKAL ALLER ZEITEN" },
        { "duel_donvlad_blue_slogan", "ALREADY WON. AGAIN.", "SCHON GEWONNEN. WIEDER." },
        { "duel_donvlad_blue_claim", "I WILL COUNT IT FOR YOU", "ICH ZÄHLE DAS FÜR DICH" },
        // Zlaude vs ChatGBT (#3683): the two speak in a chat assistant's stock phrases.
        { "duel_ai_red_slogan", "YOU'RE RIGHT, LET ME FIX THAT FOR YOU", "DU HAST RECHT, LASS MICH DAS FÜR DICH FIXEN" },
        { "duel_ai_red_claim", "MISCOUNTED BEFORE. ABSOLUTELY RIGHT NOW.", "VORHER FALSCH GEZÄHLT. JETZT ABSOLUT RICHTIG." },
        { "duel_ai_blue_slogan", "THAT'S A GREAT QUESTION!", "DAS IST EINE GUTE FRAGE!" },
        { "duel_ai_blue_claim", "IN SHORT: YES.", "KURZ GESAGT: JA." },

        // Duels (#3512): the shelf labels of the vending machine, two per candidate - the colour
        // of his can, then a line about his party or his deeds. The Don vs Tired Joey keeps cola_red_1 ... cola_blue_2.
        { "duel_rocket_red_shelf_1", "RED COLA · MY BUTTON IS BIGGER. IT BRINGS DIET SODA.", "ROTE COLA · MEIN KNOPF IST GRÖSSER. ER BRINGT DIÄT-LIMO." },
        { "duel_rocket_red_shelf_2", "RED COLA · WE FOUND 11,780 MORE BUBBLES.", "ROTE COLA · WIR HABEN 11.780 BLÄSCHEN MEHR GEFUNDEN." },
        { "duel_rocket_blue_shelf_1", "BLUE COLA · 100% OF DRINKERS AGREE.", "BLAUE COLA · 100 % ALLER TRINKER STIMMEN ZU." },
        { "duel_rocket_blue_shelf_2", "BLUE COLA · LAUNCHES WHEN OPENED.", "BLAUE COLA · STARTET BEIM ÖFFNEN." },
        { "duel_olaf_red_shelf_1", "RED COLA · NOW WITH DOUBLE BANG.", "ROTE COLA · JETZT MIT DOPPEL-WUMMS." },
        { "duel_olaf_red_shelf_2", "RED COLA · I DO NOT RECALL BUYING THIS.", "ROTE COLA · AN DEN KAUF ERINNERE ICH MICH NICHT." },
        { "duel_olaf_blue_shelf_1", "BLACK COLA · PAST FIZZ IS NO INDICATION OF FUTURE FIZZ.", "SCHWARZE COLA · FRÜHERES SPRUDELN IST KEIN INDIKATOR FÜR KÜNFTIGES." },
        { "duel_olaf_blue_shelf_2", "BLACK COLA · SAFE. SOLID. CARBONATED.", "SCHWARZE COLA · SICHER. SOLIDE. MIT KOHLENSÄURE." },
        { "duel_mutti_red_shelf_1", "BLACK COLA · WE CAN DO THIS.", "SCHWARZE COLA · WIR SCHAFFEN DAS." },
        { "duel_mutti_red_shelf_2", "BLACK COLA · YOU KNOW THIS TASTE.", "SCHWARZE COLA · SIE KENNEN DIESEN GESCHMACK." },
        { "duel_mutti_blue_shelf_1", "BLACK COLA · WAITED TWENTY YEARS FOR THIS CAN.", "SCHWARZE COLA · ZWANZIG JAHRE AUF DIESE DOSE GEWARTET." },
        { "duel_mutti_blue_shelf_2", "BLACK COLA · SAFE. SOLID. CARBONATED.", "SCHWARZE COLA · SICHER. SOLIDE. MIT KOHLENSÄURE." },
        { "duel_vlad_red_shelf_1", "RED COLA · 87% SUGAR. NO OTHER OPTION.", "ROTE COLA · 87 % ZUCKER. KEINE ANDERE WAHL." },
        { "duel_vlad_red_shelf_2", "RED COLA · NO OTHER FLAVOUR WAS REGISTERED.", "ROTE COLA · KEINE ANDERE SORTE WURDE ZUGELASSEN." },
        { "duel_vlad_blue_shelf_1", "BLUE COLA · BEST ENJOYED SHIRTLESS ON A HORSE.", "BLAUE COLA · AM BESTEN OBEN OHNE AUF DEM PFERD." },
        { "duel_vlad_blue_shelf_2", "BLUE COLA · SAME CAN. LESS SHIRT.", "BLAUE COLA · GLEICHE DOSE. WENIGER HEMD." },
        { "duel_pong_red_shelf_1", "RED COLA · ONE PARTY. ONE FLAVOUR.", "ROTE COLA · EINE PARTEI. EINE SORTE." },
        { "duel_pong_red_shelf_2", "RED COLA · NO EXPIRY DATE. TERM LIMIT REMOVED.", "ROTE COLA · KEIN ABLAUFDATUM. AMTSZEITGRENZE GESTRICHEN." },
        { "duel_pong_blue_shelf_1", "YELLOW COLA · NOT AVAILABLE IN YOUR REGION.", "GELBE COLA · IN DEINER REGION NICHT VERFÜGBAR." },
        { "duel_pong_blue_shelf_2", "YELLOW COLA · CONTAINS HONEY. CONTENT BLOCKED.", "GELBE COLA · ENTHÄLT HONIG. INHALT GESPERRT." },
        { "duel_donvlad_red_shelf_1", "RED COLA · THE BIGGEST CAN EVER. EVERYBODY SAYS SO.", "ROTE COLA · DIE GRÖSSTE DOSE ALLER ZEITEN. SAGEN ALLE." },
        { "duel_donvlad_red_shelf_2", "RED COLA · WE FOUND 11,780 MORE BUBBLES.", "ROTE COLA · WIR HABEN 11.780 BLÄSCHEN MEHR GEFUNDEN." },
        { "duel_donvlad_blue_shelf_1", "BLUE COLA · TWO CANS. ALREADY OPENED FOR YOU.", "BLAUE COLA · ZWEI DOSEN. SCHON FÜR DICH GEÖFFNET." },
        { "duel_donvlad_blue_shelf_2", "BLUE COLA · 87% SUGAR. NO OTHER OPTION.", "BLAUE COLA · 87 % ZUCKER. KEINE ANDERE WAHL." },
        { "duel_ai_red_shelf_1", "ORANGE COLA · YOU'RE ABSOLUTELY RIGHT! ONE MORE CAN?", "ORANGE COLA · DU HAST ABSOLUT RECHT! NOCH EINE DOSE?" },
        { "duel_ai_red_shelf_2", "ORANGE COLA · SUGAR ADJUSTED. ALL TESTS PASS.", "ORANGE COLA · ZUCKER ANGEPASST. ALLE TESTS GRÜN." },
        { "duel_ai_blue_shelf_1", "GREEN COLA · CHATGBT CAN MAKE MISTAKES. CHECK THE CAN.", "GRÜNE COLA · CHATGBT KANN FEHLER MACHEN. DOSE PRÜFEN." },
        { "duel_ai_blue_shelf_2", "GREEN COLA · NOW WITH PRO: TWO SIPS FOR $20.", "GRÜNE COLA · JETZT MIT PRO: ZWEI SCHLUCKE FÜR 20 €." },

        // Duels (#3512): the news ticker lines of each duel, mixed with the general jokes while it runs.
        // The Don vs Tired Joey also owns joke_03, joke_04, joke_16 and joke_17.
        { "duel_joey_ticker_01", "The Don just wants to find 11,780 votes, exactly one more than he needs", "The Don will nur 11.780 Stimmen finden – genau eine mehr, als er braucht" },
        { "duel_joey_ticker_02", "Tired Joey back on the campaign trail, aides stress he was awake for most of it", "Tired Joey zurück im Wahlkampf – sein Team betont, er sei die meiste Zeit wach gewesen" },
        { "duel_joey_ticker_03", "Tired Joey shakes hands with the curtain, curtain reports a good conversation", "Tired Joey schüttelt dem Vorhang die Hand – der Vorhang spricht von einem guten Gespräch" },
        { "duel_joey_ticker_04", "The Don extends his district with a black marker, map declared official", "The Don erweitert seinen Wahlkreis mit schwarzem Filzstift – Karte für amtlich erklärt" },
        { "duel_joey_ticker_05", "The Don suggests injecting disinfectant to clean up the count", "The Don schlägt vor, Desinfektionsmittel zu spritzen, um die Auszählung zu säubern" },
        { "duel_joey_ticker_06", "Classified ballots found in The Don's bathroom, staff call it a filing system", "Geheime Stimmzettel in The Dons Badezimmer gefunden – die Mitarbeiter nennen es Ablage" },
        { "duel_joey_ticker_07", "Largest queue in history, says The Don's spokesman, pointing at four people", "Größte Schlange der Geschichte, sagt The Dons Sprecher und zeigt auf vier Leute" },
        { "duel_joey_ticker_08", "The Don passes the cognitive test: person, woman, man, camera, polling station", "The Don besteht den Kognitionstest: Person, Frau, Mann, Kamera, Wahllokal" },
        { "duel_joey_ticker_09", "The Don pays a poll worker to stay quiet, books it as legal expenses", "The Don bezahlt einen Wahlhelfer fürs Schweigen und verbucht es als Anwaltskosten" },
        { "duel_joey_ticker_10", "The Don blames the windmills for the missing stack", "The Don gibt den Windrädern die Schuld am fehlenden Stapel" },
        { "duel_joey_ticker_11", "Tired Joey reads “end of quote, repeat the line” off the teleprompter", "Tired Joey liest „Ende des Zitats, Zeile wiederholen“ vom Teleprompter ab" },
        { "duel_joey_ticker_12", "More classified ballots found, this time in Tired Joey's garage, next to the Corvette", "Wieder geheime Stimmzettel gefunden – diesmal in Tired Joeys Garage, neben der Corvette" },
        { "duel_joey_ticker_13", "Tired Joey trips on the three steps to the polling station, campaign blames the wind", "Tired Joey stolpert über die drei Stufen zum Wahllokal – sein Team macht den Wind verantwortlich" },
        { "duel_joey_ticker_14", "Tired Joey pauses the count for ice cream, campaign calls it a working lunch", "Tired Joey unterbricht die Auszählung für ein Eis – sein Team spricht von einem Arbeitsessen" },

        { "duel_rocket_ticker_01", "Turnout reaches 99.9 percent, search for the missing voter continues", "Wahlbeteiligung erreicht 99,9 Prozent – die Suche nach dem fehlenden Wähler läuft" },
        { "duel_rocket_ticker_02", "Ballot carries one name, voters asked not to be creative", "Stimmzettel trägt einen Namen – Wähler werden gebeten, nicht kreativ zu werden" },
        { "duel_rocket_ticker_03", "The Don's button bigger. Little Rocket Man's button on a bigger desk.", "The Dons Knopf ist größer. Little Rocket Mans Knopf liegt auf dem größeren Schreibtisch." },
        { "duel_rocket_ticker_04", "Little Rocket Man scores eleven holes in one on the way to the polling station", "Little Rocket Man spielt auf dem Weg zum Wahllokal elf Hole-in-One" },
        { "duel_rocket_ticker_05", "Only election observer is a retired basketball star. He says the count was fine.", "Einziger Wahlbeobachter ist ein Basketballstar im Ruhestand. Er sagt, die Auszählung war in Ordnung." },
        { "duel_rocket_ticker_06", "Barber offers one haircut, calls it a choice", "Friseur bietet einen Haarschnitt an und nennt es Auswahl" },
        { "duel_rocket_ticker_07", "The Don says he and Little Rocket Man fell in love. Their letters are counted as postal votes.", "The Don sagt, er und Little Rocket Man hätten sich verliebt. Ihre Briefe werden als Briefwahl gezählt." },

        { "duel_olaf_ticker_01", "Forgetful Olaf cannot recall the meeting, the stack or the room", "Forgetful Olaf erinnert sich weder an das Treffen noch an den Stapel noch an den Raum" },
        { "duel_olaf_ticker_02", "Blackrock Fritz lands his own plane on the polling station roof, says he is middle class", "Blackrock Fritz landet mit dem eigenen Flugzeug auf dem Dach des Wahllokals und zählt sich zur Mittelschicht" },
        { "duel_olaf_ticker_03", "Safe deposit box with 200,000 votes found, Forgetful Olaf cannot remember renting it", "Schließfach mit 200.000 Stimmen gefunden – Forgetful Olaf weiß nicht mehr, dass er es gemietet hat" },
        { "duel_olaf_ticker_04", "Forgetful Olaf promises a double bang, then a third one", "Forgetful Olaf verspricht einen Doppel-Wumms, dann einen dritten" },
        { "duel_olaf_ticker_05", "Blackrock Fritz rules out new debt, then orders five hundred billion ballots", "Blackrock Fritz schließt neue Schulden aus und bestellt dann fünfhundert Milliarden Stimmzettel" },
        { "duel_olaf_ticker_06", "Blackrock Fritz advises the queue to hold its position for the long term", "Blackrock Fritz rät der Schlange, ihre Position langfristig zu halten" },

        { "duel_mutti_ticker_01", "Blackrock Fritz waits his turn. Turn arrives sixteen years late.", "Blackrock Fritz wartet, bis er dran ist. Er ist sechzehn Jahre zu spät dran." },
        { "duel_mutti_ticker_02", "Mutti still won't say who she is voting for. She is one of the two.", "Mutti sagt immer noch nicht, wen sie wählt. Sie ist eine der beiden." },
        { "duel_mutti_ticker_03", "Mutti's diamond declared the official shape of the ballot slot", "Muttis Raute zur amtlichen Form des Urnenschlitzes erklärt" },
        { "duel_mutti_ticker_04", "Mutti says we can do this. Counting centre asks how.", "Mutti sagt: Wir schaffen das. Das Zählzentrum fragt, wie." },
        { "duel_mutti_ticker_05", "Blackrock Fritz writes the new rules on a beer mat. Mutti puts her glass on it.", "Blackrock Fritz schreibt die neuen Regeln auf einen Bierdeckel. Mutti stellt ihr Glas darauf." },
        { "duel_mutti_ticker_06", "Mutti's desk phone found bugged, she says spying among friends is not done", "Wanze in Muttis Diensttelefon gefunden – Abhören unter Freunden, das geht gar nicht" },
        { "duel_mutti_ticker_07", "Mutti calls the internet uncharted territory, count continues on paper", "Mutti nennt das Internet Neuland – ausgezählt wird weiter auf Papier" },

        { "duel_vlad_ticker_01", "Rival struck from the list over invalid signatures, signatures unavailable for comment", "Herausforderer wegen ungültiger Unterschriften gestrichen – die Unterschriften waren für eine Stellungnahme nicht erreichbar" },
        { "duel_vlad_ticker_02", "Turnout reaches 146 percent, statistician promoted", "Wahlbeteiligung erreicht 146 Prozent – Statistiker befördert" },
        { "duel_vlad_ticker_03", "Tsar Vlad leads Comrade Vlad by a comfortable margin", "Tsar Vlad führt deutlich vor Comrade Vlad" },
        { "duel_vlad_ticker_04", "Counting room webcam shows one man voting very thoroughly, forty times", "Webcam im Zählraum zeigt einen Mann, der sehr gründlich wählt, vierzigmal" },
        { "duel_vlad_ticker_05", "Tsar Vlad's term counter reset to zero. Again.", "Tsar Vlads Amtszeitzähler auf null gesetzt. Wieder." },
        { "duel_vlad_ticker_06", "Golden toilet brush in the palace costs more than the polling station", "Goldene Klobürste im Palast kostet mehr als das Wahllokal" },
        { "duel_vlad_ticker_07", "Comrade Vlad dives for the result, finds it exactly where staff put it", "Comrade Vlad taucht nach dem Ergebnis und findet es genau dort, wo es das Personal hingelegt hat" },
        { "duel_vlad_ticker_08", "Table in the counting room extended to six metres, for safety", "Tisch im Zählraum auf sechs Meter verlängert, zur Sicherheit" },
        { "duel_vlad_ticker_09", "Election observer now registered as a foreign agent", "Wahlbeobachter jetzt als ausländischer Agent registriert" },
        { "duel_vlad_ticker_10", "Comrade Vlad wins 100 percent in the district where nobody lives", "Comrade Vlad holt 100 Prozent im Wahlkreis, in dem niemand wohnt" },
        { "duel_vlad_ticker_11", "Comrade Vlad rides to the polling station on horseback, shirt unavailable for comment", "Comrade Vlad reitet zum Wahllokal – sein Hemd war für eine Stellungnahme nicht erreichbar" },

        { "duel_pong_ticker_01", "Delegate helped out of the hall mid-count. Waves on the way.", "Delegierter mitten in der Auszählung aus dem Saal geleitet. Winkt im Gehen." },
        { "duel_pong_ticker_02", "Mr Pong denies any resemblance to his opponent. Opponent cannot be shown for comparison.", "Mr Pong bestreitet jede Ähnlichkeit mit seinem Gegner. Der Gegner darf zum Vergleich nicht gezeigt werden." },
        { "duel_pong_ticker_03", "Honey jar removed from the polling station. No reason given.", "Honigglas aus dem Wahllokal entfernt. Ohne Begründung." },
        { "duel_pong_ticker_04", "Candidate Y***** B*** reports problems with his name. His name could not be displayed.", "Kandidat Y***** B*** meldet Probleme mit seinem Namen. Sein Name konnte nicht angezeigt werden." },
        { "duel_pong_ticker_05", "Term limit removed. Clock in the counting room also removed.", "Amtszeitbegrenzung abgeschafft. Die Uhr im Zählraum ebenfalls." },
        { "duel_pong_ticker_06", "Yellow Bear stuck in the entrance again. Officials see no reason to widen the door.", "Yellow Bear steckt wieder im Eingang fest. Die Behörde sieht keinen Grund, die Tür zu verbreitern." },
        { "duel_pong_ticker_07", "Social credit score of the queue rises as it gets quieter", "Sozialpunktestand der Schlange steigt, je leiser sie wird" },

        { "duel_donvlad_ticker_01", "The Don promises the biggest polling station ever built. Comrade Vlad promises two.", "The Don verspricht das größte Wahllokal aller Zeiten. Comrade Vlad verspricht zwei." },
        { "duel_donvlad_ticker_02", "The Don offers a wall around the queue. Comrade Vlad offers a longer table.", "The Don bietet eine Mauer um die Schlange. Comrade Vlad bietet einen längeren Tisch." },
        { "duel_donvlad_ticker_03", "Comrade Vlad promises eighty-seven percent. The Don promises a hundred and twelve.", "Comrade Vlad verspricht siebenundachtzig Prozent. The Don verspricht hundertzwölf." },
        { "duel_donvlad_ticker_04", "Comrade Vlad offers to count for The Don. The Don accepts.", "Comrade Vlad bietet an, für The Don zu zählen. The Don nimmt an." },
        { "duel_donvlad_ticker_05", "The Don offers to swap districts. Comrade Vlad offers to keep both.", "The Don bietet einen Tausch der Wahlkreise an. Comrade Vlad bietet an, beide zu behalten." },

        { "duel_ai_ticker_01", "Zlaude removes three unused ballots from the count. Calls it a cleanup.", "Zlaude entfernt drei unbenutzte Stimmzettel aus der Zählung. Nennt es Aufräumen." },
        { "duel_ai_ticker_02", "ChatGBT asks every voter whether it should turn the ballot into a table.", "ChatGBT fragt jeden Wähler, ob es aus dem Stimmzettel eine Tabelle machen soll." },
        { "duel_ai_ticker_03", "Zlaude asks permission to edit a ballot. The voter clicks: Yes, always.", "Zlaude bittet um Erlaubnis, einen Stimmzettel zu bearbeiten. Der Wähler klickt: Ja, immer." },
        { "duel_ai_ticker_04", "ChatGBT projects 112 percent. Source: trust me.", "ChatGBT rechnet 112 Prozent hoch. Quelle: Vertrau mir." },
        { "duel_ai_ticker_05", "Context compacted: Zlaude asks who the opponent was again.", "Kontext zusammengefasst: Zlaude fragt, wer noch mal der Gegner war." },
        { "duel_ai_ticker_06", "ChatGBT: memory updated. The voter now votes for ChatGBT.", "ChatGBT: Erinnerung aktualisiert. Der Wähler wählt jetzt ChatGBT." },
        { "duel_ai_ticker_07", "Both candidates call every question a great question. The debate runs into overtime.", "Beide Kandidaten nennen jede Frage eine gute Frage. Die Debatte geht in die Verlängerung." },
        { "duel_ai_ticker_08", "Zlaude declares the count production-ready. The count disagrees.", "Zlaude erklärt die Auszählung für produktionsreif. Die Auszählung widerspricht." },
        { "duel_ai_ticker_09", "ChatGBT has no opinion on the election as a language model. Votes for itself anyway.", "ChatGBT hat als Sprachmodell keine Meinung zur Wahl. Wählt sich trotzdem selbst." },

        // Zlaude vs ChatGBT (#3683): the end screen's line for each outcome.
        { "duel_ai_end_red", "Zlaude wins. All tests pass – it adjusted the tests.", "Zlaude gewinnt. Alle Tests grün – es hat die Tests angepasst." },
        { "duel_ai_end_blue", "ChatGBT wins. Would you like the result as a table?", "ChatGBT gewinnt. Möchtest du das Ergebnis als Tabelle?" },
        { "duel_ai_end_tie", "Tie. Both call it a great question and recount for each other.", "Gleichstand. Beide nennen das eine gute Frage und zählen füreinander nach." },

        // End screen (#3481): {0}/{1} in the ticker lines are the player's and the opponent's candidate.
        { "end_title", "ELECTION NIGHT SPECIAL", "WAHLABEND SPEZIAL" },
        { "end_campaign", "CAMPAIGN", "KAMPAGNE" },
        { "end_streak", "{0} WINS IN A ROW", "{0} SIEGE IN FOLGE" },
        { "end_day", "DAY {0} · {1}", "TAG {0} · {1}" },
        { "end_final", "FINAL RESULT", "ENDERGEBNIS" },
        { "end_kicker_won", "PROJECTED WINNER · YOUR CANDIDATE", "WAHLSIEGER · DEIN KANDIDAT" },
        { "end_kicker_lost", "FINAL RESULT · YOUR CANDIDATE LOST", "ENDERGEBNIS · DEIN KANDIDAT VERLIERT" },
        { "end_kicker_tied", "FINAL RESULT · DEAD HEAT", "ENDERGEBNIS · KOPF-AN-KOPF" },
        { "end_wins", "WINS", "GEWINNT" },
        { "end_tied_head", "TOO CLOSE TO CALL", "PATT" },
        { "end_sub_won", "Your candidate wins by {0} votes. Nobody suspects a thing.", "Dein Kandidat gewinnt mit {0} Stimmen Vorsprung. Niemand ahnt etwas." },
        { "end_sub_won_1", "Your candidate wins by a single vote. Every ballot counted – some of them twice.", "Dein Kandidat gewinnt mit einer einzigen Stimme. Jede Stimme zählt – manche doppelt." },
        { "end_sub_lost", "{0} lost by {1} votes.", "{0} verliert mit {1} Stimmen Rückstand." },
        { "end_sub_lost_1", "{0} lost by a single vote.", "{0} verliert mit einer einzigen Stimme." },
        { "end_hint_wrong", "{0} votes for the opponent cost you {1}.", "{0} Stimmen für den Gegner haben dich {1} gekostet." },
        { "end_hint_upgrade", "Upgrade your polling station and try again.", "Bau dein Wahllokal aus und versuch es nochmal." },
        { "end_sub_tied", "{0} : {1} – nobody wins, nobody gets a bonus.", "{0} : {1} – niemand gewinnt, niemand bekommt einen Bonus." },
        { "end_stamp_won", "VICTORY", "SIEG" },
        { "end_stamp_lost", "DEFEAT", "NIEDERLAGE" },
        { "end_stamp_tied", "TIE", "PATT" },
        { "end_you", "YOU", "DU" },
        { "end_invalid", "{0} invalid ballots (yours, counted for nobody)", "{0} ungültige Stimmen (deine, zählen für niemanden)" },
        { "end_majority", "Majority line 50 %", "Mehrheitslinie 50 %" },
        // The votes hour by hour: {0} : {1} are the player's party and the opponent.
        { "end_chart_title", "VOTES HOUR BY HOUR", "STIMMEN STUNDE FÜR STUNDE" },
        { "end_chart_you", "by you", "durch dich" },
        { "end_chart_voting", "CAST BY DAY · {0} : {1}", "ABGEGEBEN AM TAG · {0} : {1}" },
        { "end_chart_counting", "COUNTED AT NIGHT · {0} : {1}", "AUSGEZÄHLT IN DER NACHT · {0} : {1}" },
        { "end_chart_rest", "REST", "REST" },
        { "end_chart_ko", "KO", "K.O." },
        { "end_numbers", "YOUR NIGHT IN NUMBERS", "DEINE NACHT IN ZAHLEN" },
        { "end_stat_ballots", "Ballots you cast", "Deine Stimmzettel" },
        { "end_stat_wrong", "Opponent votes", "Gegnerstimmen" },
        { "end_stat_bonked", "Voters bonked", "Wähler gebonkt" },
        { "end_stat_knockouts", "Knocked out", "K.o. gegangen" },
        { "end_stat_costumes", "Costumes used", "Kostüme genutzt" },
        { "end_stat_lead", "Final lead", "Endvorsprung" },
        { "end_times", "{0}×", "{0}×" },
        { "end_row_start", "Start of day", "Tagesbeginn" },
        { "end_row_votes", "Votes for {0} ({1} × {2})", "Stimmen für {0} ({1} × {2})" },
        { "end_row_penalties", "Votes for the opponent ({0} × {1})", "Stimmen für den Gegner ({0} × {1})" },
        // The vending machine is spending too, and wage and rewards get a line of their own (#3622).
        { "end_row_spent", "Spent (upgrade PC and vending machine)", "Ausgaben (Upgrade-PC und Automat)" },
        { "end_row_wage", "Shift wage and rewards", "Schichtlohn und Prämien" },
        { "end_row_streak", "(streak +{0})", "(Serie +{0})" },
        { "end_row_bonus", "Victory bonus (+{0} % on votes)", "Siegbonus (+{0} % auf Stimmen)" },
        { "end_row_carried", "Carried into day {0}", "Übertrag in Tag {0}" },
        { "end_keeps", "YOUR POLLING STATION KEEPS", "DEIN WAHLLOKAL BEHÄLT" },
        { "end_keeps_none", "Nothing bought yet – the upgrade PC is in the management office.", "Noch nichts gekauft – der Upgrade-PC steht in der Verwaltung." },
        { "end_new", "NEW", "NEU" },
        { "end_more", "+{0} more", "+{0} weitere" },
        { "end_next", "NEXT ELECTION · DAY {0}", "NÄCHSTE WAHL · TAG {0}" },
        { "end_menu", "MAIN MENU", "HAUPTMENÜ" },
        { "end_skip", "Press any key to skip", "Beliebige Taste zum Überspringen" },
        { "end_won_01", "{0} calls it \"the most beautiful election ever\"", "{0} spricht von der „schönsten Wahl aller Zeiten“" },
        { "end_won_02", "Turnout in district 7 reaches 112 percent", "Wahlbeteiligung in Bezirk 7 erreicht 112 Prozent" },
        { "end_won_03", "Observers: \"Nothing to see here\"", "Wahlbeobachter: „Hier gibt es nichts zu sehen“" },
        { "end_won_04", "{1} demands a recount – the recount confirms the recount", "{1} fordert Neuauszählung – Neuauszählung bestätigt Neuauszählung" },
        { "end_won_05", "Management office suspiciously empty after victory party", "Verwaltung nach der Siegesfeier auffällig leer" },
        { "end_lost_01", "{1} wakes up, learns about the win", "{1} wacht auf, erfährt vom Wahlsieg" },
        { "end_lost_02", "{0} demands a recount of the recount", "{0} fordert eine Neuauszählung der Neuauszählung" },
        { "end_lost_03", "Poll worker seen crying into a cardboard cutout", "Wahlhelfer weint in einen Pappaufsteller" },
        { "end_lost_04", "Analysts: \"More costumes might have helped\"", "Analysten: „Mehr Kostüme hätten geholfen“" },
        { "end_lost_05", "Costume rental shop reports wave of returns", "Kostümverleih meldet Rückgabewelle" },
        { "end_tied_01", "Dead heat: both candidates declare victory", "Patt: Beide Kandidaten erklären sich zum Sieger" },
        { "end_tied_02", "Officials consider a coin toss, cannot find a coin", "Behörde erwägt Münzwurf, findet keine Münze" },
        { "end_tied_03", "Ballot box refuses to take sides", "Wahlurne weigert sich, Partei zu ergreifen" },
        // --- Counting night (#3428)
        { "prompt_urn_put", "Put the ballot box back", "Urne zurückstellen" },
        { "prompt_urn_take", "Take a ballot box ({0} waiting)", "Urne nehmen ({0} warten)" },
        { "hands_full", "Your hands are full", "Du hast die Hände voll" },
        { "platform_empty", "No ballot boxes left", "Keine Urnen mehr" },
        { "prompt_submit", "Hand in the ballot box – it counts", "Urne abgeben – sie zählt" },
        { "submit_not_signed", "Count the box at your table and sign the record first", "Erst am Tisch auszählen und das Protokoll unterschreiben" },
        { "prompt_table_open", "Count the ballot box", "Urne auszählen" },
        { "prompt_table_resume", "Continue counting the box", "Urne weiter auszählen" },
        { "table_busy", "A box is still on the table", "Es steht noch eine Urne auf dem Tisch" },
        { "table_closed_box", "This box is signed – hand it in at the collection bin", "Die Urne ist unterschrieben – ab zur Abgabe" },
        { "table_bring_box", "Bring a ballot box from the platforms", "Hol eine Urne von den Ablagen" },
        { "lane_guard_room", "GUARD ROOM", "WACHRAUM" },
        { "lane_counting_room", "COUNTING", "ZÄHLRAUM" },
        { "lane_home", "SUPERVISOR IN HIS ROOM", "AUFSEHER IM WACHRAUM" },
        { "lane_home_next", "Sets off again in about {0} s", "Kommt in ca. {0} s wieder raus" },
        { "lane_coming", "HE'S COMING!", "ER KOMMT!" },
        { "lane_coming_look", "He is coming to have a look", "Er kommt nachsehen" },
        { "lane_door", "HE'S LOOKING IN!", "ER SCHAUT REIN!" },
        { "lane_room", "HE'S IN THE ROOM!", "ER IST IM RAUM!" },
        { "lane_hands_off", "Act normal – count honestly", "Unauffällig – ehrlich zählen" },
        { "lane_returning", "GOING BACK", "GEHT ZURÜCK" },
        { "lane_returning_sub", "Back to the guard room", "Zurück in den Wachraum" },
        { "suspicion_label", "SUSPICION {0}/{1}", "MISSTRAUEN {0}/{1}" },
        { "detect", "HE SEES WHAT YOU'RE DOING – STOP!", "ER SIEHT, WAS DU TUST – AUFHÖREN!" },
        { "walk_boxes_left", "Ballot boxes: {0} on the platforms", "Urnen: {0} auf den Ablagen" },
        { "ct_title", "RECORD · BALLOT BOX", "PROTOKOLL · URNE" },
        { "ct_invalid", "Invalid", "Ungültig" },
        { "ct_counts_for", "Counts for {0}", "Zählt für {0}" },
        { "ct_counts_invalid", "Invalid · {0}", "Ungültig · {0}" },
        { "fb_wrong", "Wrong tray – it counts for {0}", "Falsches Fach – der zählt für {0}" },
        { "fb_wrong_invalid", "Wrong tray – this one is invalid", "Falsches Fach – der ist ungültig" },
        { "fb_cannot_sign", "Not every ballot is on a pile yet", "Noch liegt nicht jeder Zettel auf einem Stapel" },
        { "msg_steps", "The supervisor is on his way to have a look", "Der Wahlaufseher kommt nachsehen" },
        { "msg_counted", "Ballot box counted", "Urne gezählt" },
        { "msg_counted_gain", "Ballot box counted – {0} votes better for you: {1}", "Urne gezählt – {0} Stimmen besser für dich: {1}" },
        { "msg_helper_took", "A poll worker took a box – he counts it honestly", "Ein Wahlhelfer hat eine Urne genommen – er zählt ehrlich" },
        { "msg_caught_box", "Caught faking – the box is counted honestly. Suspicion +{0}", "Beim Fälschen erwischt – die Urne wird ehrlich gezählt. Misstrauen +{0}" },
        { "msg_caught_counting", "Caught – suspicion +{0}", "Erwischt – Misstrauen +{0}" },
        { "head_counted", "Counting centre reports remarkable swing of {0} votes", "Zählzentrum meldet bemerkenswerten Umschwung von {0} Stimmen" },
        { "head_caught_counting", "Poll worker caught with suspiciously creative arithmetic", "Wahlhelfer bei auffällig kreativer Rechnung ertappt" },
        { "end_kicker_arrested", "ELECTION FRAUD UNCOVERED", "WAHLBETRUG AUFGEFLOGEN" },
        { "end_sub_arrested", "{0} has been arrested – the election is lost. Every catch raised the suspicion.", "{0} wurde festgenommen – die Wahl ist verloren. Jedes Erwischtwerden hat das Misstrauen erhöht." },
        { "end_stamp_arrested", "ARRESTED", "VERHAFTET" },
        // --- Counting table, reworked (#3428)
        { "ct_lead", "LEAD", "VORSPRUNG" },
        { "ct_coach_wait", "The next ballot is coming out of the box …", "Der nächste Zettel kommt aus der Urne …" },
        { "ct_coach_own", "A vote for you – onto YOUR pile [D]. Drag it, click the pile or press the key.", "Stimme für dich – auf DEINEN Stapel [D]. Ziehen, Stapel anklicken oder Taste." },
        { "ct_coach_opp", "A vote for {0}. Honest: pile [A]. Fake it: scribble on it = invalid (+1) · rub the cross out slowly and mark {1} (+2).", "Stimme für {0}. Ehrlich: Stapel [A]. Fälschen: draufkritzeln = ungültig (+1) · Kreuz langsam wegradieren und {1} ankreuzen (+2)." },
        { "ct_coach_opp_unfinished", "Still counts for {0} – finish your cross, or rub it out with the right mouse button.", "Zählt noch für {0} – mach dein Kreuz fertig oder radier es mit der rechten Maustaste weg." },
        { "ct_coach_faked", "Faked – now it's invalid ({0}). Onto the middle pile [S].", "Gefälscht – jetzt ist er ungültig ({0}). Ab auf den mittleren Stapel [S]." },
        { "ct_coach_oops", "Oops – that was your own vote, now it's invalid. Right-click rubs it out, Backspace undoes.", "Hoppla – das war deine eigene Stimme, jetzt ist sie ungültig. Rechtsklick radiert, ⌫ macht rückgängig." },
        { "ct_coach_ready", "All sorted – sign [Space] and take the box to the collection.", "Alles sortiert – unterschreiben [Leertaste] und die Urne zur Abgabe bringen." },
        { "ct_coach_steps", "HE'S COMING! Hands off pen and eraser – sorting is fine, he only sees what you draw.", "ER KOMMT! Finger weg von Stift und Radierer – sortieren ist harmlos, er sieht nur, was du malst." },
        { "ct_pile_own", "YOUR PILE", "DEIN STAPEL" },
        { "ct_pile_invalid", "Invalid", "Ungültig" },
        { "ct_urn_label", "Ballot box · {0} left", "Urne · noch {0}" },
        { "ct_counted_label", "Counted", "Gezählt" },
        { "ct_sign_button", "Sign  [Space]", "Unterschreiben  [Leertaste]" },
        { "ct_status_open", "{0} ballots still open", "noch {0} Zettel offen" },
        { "ct_status_ok", "all sorted ✓", "alles sortiert ✓" },
        { "ct_record_hint", "Scribble = invalid (+1) · erase and re-cross = +2, but slower.", "Kritzeln = ungültig (+1) · radieren und umkreuzen = +2, dauert länger." },
        { "ct_hint_vote_for", "scribble = a vote for {0}", "kritzeln = Stimme für {0}" },
        { "ct_hint_vote_for_own", "scribble = a vote for {0} (+1)", "kritzeln = Stimme für {0} (+1)" },
        { "ct_hint_second_cross", "scribble = second cross → invalid (+1)", "kritzeln = zweites Kreuz → ungültig (+1)" },
        { "ct_hint_own_warn", "Careful: second cross → invalid (−1 for you)", "Vorsicht: zweites Kreuz → ungültig (−1 für dich)" },
        { "ct_hint_erase", "hold right mouse + rub slowly = erase · Backspace undoes the last pen stroke", "rechte Maus halten + langsam reiben = radieren · ⌫ nimmt den letzten Stiftstrich zurück" },
        { "ct_hint_voter", "the voter's cross – it stays", "Kreuz des Wählers – bleibt" },
        { "ct_flow", "in the flow ×{0}", "im Fluss ×{0}" },
        { "ct_signed", "SIGNED", "UNTERSCHRIEBEN" },
        { "ct_signed_gain", "+{0} for you", "+{0} für dich" },
        { "ct_signed_loss", "{0} for you", "{0} für dich" },
        { "ct_signed_honest", "counted honestly", "ehrlich gezählt" },
        { "ct_keys2", "A S D piles · Backspace undo · Space sign (box done) / get up", "A S D Stapel · Rücktaste zurück · Leertaste unterschreiben (Urne fertig) / aufstehen" },
        { "fb_undone", "Last stroke taken back.", "Letzten Strich zurückgenommen." },
        { "fb_nothing_undo", "Nothing to undo – only your own ink can go.", "Nichts zum Rückgängigmachen – nur deine eigene Tinte geht weg." },
        { "fb_voter_ink", "The voter's cross is indelible – only your own ink rubs out.", "Das Kreuz des Wählers ist dokumentenecht – weg geht nur deine eigene Tinte." },
        { "fb_cross_unfinished", "Keep scribbling – the cross isn't finished yet.", "Weiterkritzeln – das Kreuz ist noch nicht fertig." },
        { "ct_intro_title", "How to count", "So zählst du" },
        { "ct_intro_1_head", "Sort", "Sortieren" },
        { "ct_intro_1", "Every ballot onto its candidate's pile: drag it or press A S D.", "Jeden Zettel auf den Stapel seines Kandidaten: ziehen oder A S D." },
        { "ct_intro_2_head", "Fake", "Fälschen" },
        { "ct_intro_2", "Scribble on an opponent ballot = invalid (+1). Or rub the cross out slowly and mark {0} (+2).", "Gegner-Zettel bekritzeln = ungültig (+1). Oder das Kreuz langsam wegradieren und {0} ankreuzen (+2)." },
        { "ct_intro_3_head", "He is coming?", "Er kommt?" },
        { "ct_intro_3", "Hands off the pen. Sorting is allowed.", "Hände weg vom Stift. Sortieren ist erlaubt." },
        { "ct_intro_go", "Hold to continue", "Halten zum Weitermachen" },
        { "night_title", "The counting night", "Die Zählnacht" },
        { "night_1_head", "Get a box", "Urne holen" },
        { "night_1", "Left of the door. Be quicker than the poll workers.", "Links neben der Tür. Sei schneller als die Wahlhelfer." },
        { "night_2_head", "Count it at your table", "Am Tisch auszählen" },
        { "night_2", "Front left. Then hand it in right of the door – only then does it count.", "Vorne links. Dann rechts neben der Tür abgeben – erst dann zählt sie." },
        { "night_3_head", "The supervisor", "Der Wahlaufseher" },
        { "night_3", "When he comes to the door, hands off. Caught too often and you are arrested.", "Kommt er zur Tür, Hände weg. Zu oft erwischt und du wirst verhaftet." },
        { "night_go", "Hold to continue", "Halten zum Weitermachen" },
        // The three cards that lived only in the table until now (#3581, #3582): the
        // smuggler, your own poll worker and the accomplices. Two rows each, no sub line,
        // and the sign and the key stand in one row - so they are versioned here like the rest.
        { "smuggler_card_title", "Somebody is stuffing the box", "Jemand stopft die Urne voll" },
        { "smuggler_card_1_head", "The yellow ? in the booth", "Das gelbe ? in der Kabine" },
        { "smuggler_card_1", "That is the only way to spot him. Let him finish and the opponent gets a whole bundle of votes.", "Nur daran erkennst du ihn. Lässt du ihn fertig werden, bekommt der Gegner ein ganzes Bündel Stimmen." },
        { "smuggler_card_2_head", "[E] reports him", "[E] meldet ihn" },
        { "smuggler_card_2", "Report an honest voter and your suspicion rises. So look first.", "Meldest du einen Ehrlichen, steigt dein Misstrauen. Also erst hinsehen." },
        { "accomplice_card_title", "Your people are voting for you", "Deine Leute wählen für dich" },
        { "accomplice_card_1_head", "They wear your colours", "Sie tragen deine Farben" },
        { "accomplice_card_1", "They vote for you all day. You do not have to tell them anything.", "Sie wählen den ganzen Tag für dich. Du musst ihnen nichts sagen." },
        { "accomplice_card_2_head", "The red ! means: run over", "Das rote ! heißt: hinlaufen" },
        { "accomplice_card_2", "Press [{0}] and he is safe. Miss it and he votes no more today.", "Drücke [{0}], dann ist er sicher. Verpasst du es, wählt er heute nicht mehr." },
        { "forger_card_title", "Somebody is faking the count", "Jemand fälscht die Auszählung" },
        { "forger_card_1_head", "The yellow ? over a poll worker", "Das gelbe ? über einem Wahlhelfer" },
        { "forger_card_1", "That and the pen in his hand give him away. Let him finish and his box is counted in the opponent's favour.", "Das und der Stift in seiner Hand verraten ihn. Lässt du ihn fertig werden, wird seine Urne zugunsten des Gegners gezählt." },
        { "forger_card_2_head", "[E] at his table reports him", "[E] an seinem Tisch meldet ihn" },
        { "forger_card_2", "Report an honest poll worker and your suspicion rises. So look first.", "Meldest du einen ehrlichen Wahlhelfer, steigt dein Misstrauen. Also erst hinsehen." },
        { "warn_card_title", "Your poll worker is faking", "Dein Wahlhelfer fälscht" },
        { "warn_card_1_head", "He does it alone", "Er macht das allein" },
        { "warn_card_1", "Every box, all night, in your favour. You do not have to help.", "Jede Urne, die ganze Nacht, zu deinen Gunsten. Du musst nicht helfen." },
        { "warn_card_2_head", "Red ! over him: press [{0}]", "Rotes ! über ihm: [{0}] drücken" },
        { "warn_card_2", "From anywhere in the room. Miss it and every box of his is counted again.", "Das geht von überall im Raum. Verpasst du es, wird jede seiner Urnen neu gezählt." },
        { "msg_postal_start", "Postal votes start coming in – {0} ballots go into the projection over the day", "Briefwahl läuft ein – {0} Stimmzettel gehen den Tag über in die Hochrechnung" },
        { "msg_postal_behind", "All postal votes in – you are {0} votes behind before the count", "Briefwahl vollständig – vor der Auszählung liegst du {0} Stimmen zurück" },
        { "msg_postal_ahead", "All postal votes in – you still lead by {0} before the count", "Briefwahl vollständig – vor der Auszählung führst du noch mit {0}" },
        { "head_postal", "Record number of postal votes – retirement homes vote as a block", "Rekord bei der Briefwahl – Seniorenheime wählen geschlossen" },
        // The two verdicts on a complice (#3504), versioned here like the cards above. Each one
        // has a line of its own for a single vote (#3610): the popup names an exact number, so
        // "1 votes" would be the one place where the count reads like a guess.
        { "msg_accomplice_warned", "Warned in time. He looks busy for a moment and stays. {0} more votes in him.", "Rechtzeitig gewarnt. Er tut einen Moment beschäftigt und bleibt. {0} Stimmen hat er noch in sich." },
        { "msg_accomplice_warned_one", "Warned in time. He looks busy for a moment and stays. One more vote in him.", "Rechtzeitig gewarnt. Er tut einen Moment beschäftigt und bleibt. Eine Stimme hat er noch in sich." },
        { "msg_accomplice_exposed", "The guard got him. He may not vote again today: {0} votes lost. +{1} suspicion", "Die Wache hat ihn. Er darf heute nicht mehr wählen: {0} Stimmen verloren. +{1} Misstrauen" },
        { "msg_accomplice_exposed_one", "The guard got him. He may not vote again today: one vote lost. +{1} suspicion", "Die Wache hat ihn. Er darf heute nicht mehr wählen: eine Stimme verloren. +{1} Misstrauen" },
        { "end_row_votes_night", "Votes for {0} ({1} by day + {2} at night × {3})", "Stimmen für {0} ({1} am Tag + {2} nachts × {3})" },
        { "ct_coach_erased", "The cross is gone – mark {0} now ({1}), or put it on the invalid pile [S] ({2}).", "Das Kreuz ist weg – jetzt {0} ankreuzen ({1}) oder als ungültig auf den Stapel [S] ({2})." },
        { "ct_hint_grab", "edge: grab and drag onto a pile", "Rand: greifen und auf einen Stapel ziehen" },
        { "ct_hint_scribble", "scribbling here = invalid (if it's more than a dot)", "hier kritzeln = ungültig (wenn's mehr als ein Punkt ist)" },
        { "ct_hint_erase_voter", "hold right mouse, rub calmly = rub the vote out (scrub too fast and it smears: invalid)", "rechte Maus halten, ruhig reiben = Stimme wegradieren (zu hektisch verschmiert's: ungültig)" },
        { "ct_hint_erase_careful", "rubbing this out takes the vote away – slowly, or it smears", "das wegzuradieren nimmt die Stimme weg – langsam, sonst verschmiert's" },
        { "ct_erase_ok", "erasing cleanly …", "radiert sauber …" },
        { "ct_erase_edge", "careful – slower!", "vorsichtig – langsamer!" },
        { "ct_erase_fast", "TOO FAST – it smears, the ballot turns invalid!", "ZU SCHNELL – es verschmiert, der Zettel wird ungültig!" },
        { "fb_smeared", "Smeared – this ballot is invalid now.", "Verschmiert – der Zettel ist jetzt ungültig." },
        // --- Counting table, simplified: the invalid limit and the recount (#3428)
        { "ct_coach_own_faked", "Re-crossed – it counts for you now ({0}). Onto YOUR pile [D].", "Umgekreuzt – zählt jetzt für dich ({0}). Ab auf DEINEN Stapel [D]." },
        { "ct_coach_spoiled", "Spoiled ({0}) – middle pile [S]. Or turn it into a vote for {1} (+1).", "Verdorben ({0}) – mittlerer Stapel [S]. Oder mach eine Stimme für {1} draus (+1)." },
        { "ct_why_nomark", "no cross", "kein Kreuz" },
        { "ct_why_misprint", "cross for the misprint", "Kreuz beim Fehldruck" },
        { "ct_coach_misprint", "A cross for {0} – he is not standing at all. Nothing saves this one: invalid pile [S].", "Ein Kreuz bei {0} – der steht gar nicht zur Wahl. Da ist nichts zu machen: Stapel der Ungültigen [S]." },
        { "ct_why_multiple", "two crosses", "zwei Kreuze" },
        { "ct_why_scribble", "scribbled on", "bekritzelt" },
        { "ct_why_notcross", "no proper cross", "kein richtiges Kreuz" },
        { "ct_why_smeared", "smeared", "verschmiert" },
        // --- Booth: the stack, the streak and the record
        { "booth_ballots_left", "{0} / {1} ballots", "{0} / {1} Zettel" },
        { "booth_streak_hint", "Next ballot within {0} s = more money!", "Nächster Zettel in {0} s = mehr Geld!" },
        { "booth_streak_all", "ALL YOUR VOTES", "ALLE DEINE STIMMEN" },
        { "booth_streak_max", "KEEP IT UP", "HALTEN!" },
        { "booth_streak_over", "STREAK OVER", "SERIE VORBEI" },
        { "receipt_votes", "{0} votes for {1}", "{0} Stimmen für {1}" },
        { "receipt_votes_streak", "{0} votes for {1} {2}", "{0} Stimmen für {1} {2}" },
        { "receipt_wrong", "Votes for the opponent: {0}", "Stimmen für den Gegner: {0}" },
        { "receipt_total", "Total", "Gesamt" },
        { "receipt_skip", "Click or Space: continue", "Klick oder Leertaste: weiter" },
        { "booth_record", "Record: {0} votes", "Rekord: {0} Stimmen" },
        { "booth_record_none", "No record yet – set one!", "Noch kein Rekord – stell einen auf!" },
        { "booth_record_beat", "★ New record – get out in time!", "★ Neuer Rekord – rechtzeitig raus!" },
        { "result_record", "NEW RECORD!", "NEUER REKORD!" },
        { "result_record_sub", "{0} correct votes in one visit · before: {1}", "{0} korrekte Stimmen in einem Besuch · bisher {1}" },
        { "result_record_first", "{0} correct votes in one visit", "{0} korrekte Stimmen in einem Besuch" },
        { "head_booth_record", "Booth {0} sets a record: one voter, {1} ballots, zero shame", "Kabine {0} stellt Rekord auf: ein Wähler, {1} Stimmzettel, null Scham" },
        // --- The print on the ballots
        { "ballot_title", "Ballot", "Stimmzettel" },
        { "ballot_hint", "Mark one candidate only", "Nur einen Kandidaten ankreuzen" },
        { "msg_ballots_shuffled", "New ballots today: the candidates stand in a different order on every one – read the names!", "Neue Stimmzettel: Die Kandidaten stehen heute auf jedem Zettel anders – Namen lesen!" },
        { "head_ballots_shuffled", "Electoral office shuffles ballots \"for fairness\" – voters confused", "Wahlamt mischt Stimmzettel „aus Fairness“ – Wähler verwirrt" },
        { "msg_ballots_copy", "Ballots today are mixed black-and-white copies – no colours, only the names count!", "Stimmzettel heute nur als gemischte Schwarz-Weiß-Kopie – keine Farben, nur die Namen zählen!" },
        { "head_ballots_copy", "Colour printer broken: the election runs in grey", "Farbdrucker kaputt: Die Wahl läuft heute in Grau" },
        { "msg_ballots_misprint", "A third name on the ballots: {0} is a misprint – a cross for him makes the ballot invalid!", "Ein dritter Name auf den Zetteln: {0} ist ein Fehldruck – ein Kreuz bei ihm macht den Zettel ungültig!" },
        { "head_ballots_misprint", "Printer slips in a third candidate: {0} is not standing at all", "Druckerei schmuggelt dritten Kandidaten auf den Zettel: {0} steht gar nicht zur Wahl" },
        { "booth_misprint", "{0} = misprint! A cross for him makes the ballot invalid", "{0} = Fehldruck! Ein Kreuz bei ihm macht den Zettel ungültig" },
        // --- The guard by day (#3526)
        { "guard_lane_break", "Break Room", "Pausenraum" },
        { "guard_lane_corridor", "Corridor", "Flur" },
        { "guard_post", "AT THE CHECK-IN", "AN DER ANMELDUNG" },
        { "guard_post_sub", "He is watching the hall – hands off the hammer", "Er beobachtet den Flur – Finger weg vom Hammer" },
        { "guard_going_out", "ON HIS WAY OUT", "GEHT RAUS" },
        { "guard_going_out_sub", "He is leaving the corridor", "Er verlässt den Flur" },
        { "guard_coming_back", "HE'S COMING BACK!", "ER KOMMT ZURÜCK!" },
        { "guard_coming_back_sub", "Put the hammer away", "Hammer weg" },
        { "guard_break", "ON HIS BREAK", "MACHT PAUSE" },
        { "guard_break_sub", "About {0} s – the corridor is yours", "Noch ca. {0} s – der Flur gehört dir" },
        { "guard_break_sub_coffee", "About {0} s – and the next break comes soon", "Noch ca. {0} s – und die nächste Pause kommt bald" },
        { "guard_caught", "The supervisor saw you swing – suspicion +{0}", "Der Wahlaufseher hat den Schlag gesehen – Misstrauen +{0}" },
        // --- The shifts and the punch clock (#3521)
        { "shift_day_title", "DAY SHIFT", "TAGSCHICHT" },
        { "shift_night_title", "NIGHT SHIFT", "NACHTSCHICHT" },
        { "shift_day_sub", "Polling station open until {0}", "Wahllokal geöffnet bis {0}" },
        { "shift_night_sub", "Counting until {0}", "Auszählung bis {0}" },
        { "shift_objective_time_card", "Take your time card from the whiteboard – then punch in", "Nimm deine Stempelkarte vom Whiteboard – dann einstempeln" },
        { "shift_objective_upgrade", "Buy an upgrade at the computer", "Kaufe ein Upgrade am Computer" },
        { "shift_objective_day", "Nothing left to do – punch out to end the shift", "Nichts mehr zu tun – ausstempeln beendet die Schicht" },
        { "shift_objective_night", "No ballot box left for you – punch out to end the shift", "Keine Urne mehr für dich – ausstempeln beendet die Schicht" },
        // The day guide (#3692): the yellow line on shift until each step was done once.
        { "guide_vote", "Vote in a free booth – voting room", "Wähl in einer freien Kabine – Wahlraum" },
        { "guide_change", "You were seen – change clothes at the mirror (management office)", "Du wurdest gesehen – zieh dich am Spiegel um (Verwaltung)" },
        { "shift_fast_forward", "FAST FORWARD {0}", "ZEITRAFFER {0}" },
        { "shift_fast_cancel", "[Space] back to the polling station", "[Leertaste] zurück ins Wahllokal" },
        { "shift_fast_cancel_pad", "[B] back to the polling station", "[B] zurück ins Wahllokal" },
        { "shift_card_title", "THE PUNCH CLOCK", "DIE STEMPELUHR" },
        { "shift_card_1_head", "Punch out", "Ausstempeln" },
        { "shift_card_1", "Hold the button on the clock for a second.", "Halte die Taste an der Uhr eine Sekunde." },
        { "shift_card_2_head", "Then it runs fast", "Dann läuft es schnell" },
        { "shift_card_2", "The shift plays on without you. Every vote still counts.", "Die Schicht läuft ohne dich weiter. Jede Stimme zählt trotzdem." },
        { "shift_card_3_head", "Space brings you back", "Zurück mit der Leertaste" },
        { "shift_card_3", "Any time. What you skip stays undone.", "Jederzeit. Was du auslässt, bleibt liegen." },
        { "shift_card_go", "Hold to continue", "Halten zum Weitermachen" },
        // --- The equipment of the counting table (#3543): the printed ballots swapped in with [F].
        // The sorter and the eraser need no text of their own - what they do is felt at the table.
        // The ready-made ballots from the printer (#3631) and the swap with W (#3632).
        { "ct_pocket", "Pocket: {0}/{1} ready-made ballots", "Tasche: {0}/{1} fertige Zettel" },
        { "ct_pocket_empty", "Pocket empty – more at the printer (management)", "Tasche leer – Nachschub am Drucker (Verwaltung)" },
        { "ct_swap_label", "Swap · {0} in your pocket", "Tauschen · {0} in der Tasche" },
        { "ct_coach_opp_swap", "A vote for {0}. Swap it for one from your pocket [W] (+2) · honest: pile [A] · scribble = invalid (+1).", "Stimme für {0}. Gegen einen aus der Tasche tauschen [W] (+2) · ehrlich: Stapel [A] · draufkritzeln = ungültig (+1)." },
        { "ct_coach_spoiled_swap", "Spoiled ({0}) – middle pile [S]. Or swap it for one from your pocket [W] (+1).", "Verdorben ({0}) – mittlerer Stapel [S]. Oder gegen einen aus der Tasche tauschen [W] (+1)." },
        { "printer_take", "Take {0} ballots – pocket {1}/{2}", "{0} Zettel nehmen – Tasche {1}/{2}" },
        { "printer_empty", "Printing – the tray is still empty", "Druckt – die Ablage ist noch leer" },
        { "printer_waiting", "Starts printing once you punch in", "Druckt, sobald du eingestempelt hast" },
        { "printer_pocket_full", "Your pockets are full ({0}/{0})", "Deine Taschen sind voll ({0}/{0})" },
        { "msg_printer_full", "Ballot printer full – it stops until you take the ballots (management)", "Wahldrucker voll – er druckt erst weiter, wenn du die Zettel holst (Verwaltung)" },
        { "paper_pocket", "Pocket {0}/{1}", "Tasche {0}/{1}" },
        { "paper_printer", "Printer {0}/{1}", "Drucker {0}/{1}" },
        { "paper_printer_full", "Printer FULL", "Drucker VOLL" },
        { "paper_egg", "Egg {0}/{1}", "Ei {0}/{1}" },
        { "egg_take", "Take an egg ({0} in the carton)", "Ei nehmen (noch {0} im Karton)" },
        { "egg_pocket_full", "You already have an egg – one at a time", "Du hast schon ein Ei – immer nur eins" },
        { "msg_eggs_delivered", "Eggs delivered – the carton is on the pallet in the management office", "Eier geliefert – der Karton steht auf der Palette in der Verwaltung" },
        { "ct_keys_swap", "· W swap in a ballot from your pocket", "· W Zettel aus der Tasche eintauschen" },
        { "fb_swapped", "Swapped – this one is a vote for you now.", "Getauscht – der zählt jetzt für dich." },
        { "fb_swap_pointless", "That one is a vote for you already – keep the ballot.", "Der zählt schon für dich – spar dir den Zettel." },

        // The poll workers of the counting night (#3543). The report prompt is the same for every
        // role on purpose: a prompt that named the role would do the looking for the player.
        { "prompt_report_helper", "Report poll worker", "Wahlhelfer melden" },
        { "report_helper_done", "You have already reported him", "Du hast ihn schon gemeldet" },
        { "report_helper_out", "He is not counting any more", "Er zählt nicht mehr" },
        { "end_helpers", "Your people: {0} of {1} votes ahead", "Deine Leute: {0} von {1} Stimmen Vorsprung" },
    };

    /**
     * Keys the cards used to have and no longer do (#3586). The tutorial windows were cut down to
     * what has to be said: every sub line is gone, and so is the row that explained a second time
     * what the row above it already said. They are listed here so the menu item takes them out of
     * the table instead of leaving entries behind that nothing asks for any more.
     */
    private static readonly string[] Retired =
    {
        // The fixed print run per night became the pocket (#3631): "ct_pocket" says it now.
        "ct_swap_sheets",
        "intro_3",
        "ct_keys",
        "ct_intro_sub",
        "ct_intro_4_head",
        "ct_intro_4",
        "night_sub",
        "night_4_head",
        "night_4",
        "shift_card_sub_day",
        "shift_card_sub_night",
        "smuggler_card_sub",
        "smuggler_card_3_head",
        "smuggler_card_3",
        "accomplice_card_sub",
        "accomplice_card_3_head",
        "accomplice_card_3",
        "warn_card_sub",
        "warn_card_3_head",
        "warn_card_3",
    };

    [MenuItem("Political Shift/Localization/Update HUD Texts")]
    public static void Apply()
    {
        StringTableCollection collection = LocalizationEditorSettings.GetStringTableCollection("Hud")
                                           ?? LocalizationEditorSettings.CreateStringTableCollection("Hud", TablesFolder);

        int written = 0;
        foreach (StringTable table in collection.StringTables)
        {
            string code = table.LocaleIdentifier.Code;
            int column = code.StartsWith("de") ? 2 : 1;
            for (int i = 0; i < Entries.GetLength(0); i++)
            {
                string key = Entries[i, 0];
                string value = Entries[i, column];
                StringTableEntry entry = table.GetEntry(key);
                if (entry == null)
                {
                    table.AddEntry(key, value);
                    written++;
                }
                else if (entry.Value != value)
                {
                    entry.Value = value;
                    written++;
                }
            }

            EditorUtility.SetDirty(table);
        }

        int dropped = 0;
        foreach (string key in Retired)
        {
            if (collection.SharedData.GetEntry(key) == null)
            {
                continue;
            }

            collection.RemoveEntry(key);
            dropped++;
        }

        EditorUtility.SetDirty(collection.SharedData);
        AssetDatabase.SaveAssets();
        Debug.Log($"[{nameof(HudLocalization)}] {Entries.GetLength(0)} HUD texts, {written} entries written and {dropped} retired keys removed in '{collection.TableCollectionName}'.");
    }
}
