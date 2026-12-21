using System.Collections.Generic;
using System.Linq;

namespace Skrib;

/// <summary>
/// All user-facing UI strings in one table, keyed by stable ids, with one translation per
/// supported language. English is the source of truth; French, Spanish, German and Brazilian
/// Portuguese follow the same order everywhere, so adding a language only means adding one
/// column per entry.
/// Deliberately free of any WinUI dependency so coverage stays verifiable headlessly
/// (same contract as LanguageHelper / SettingsDefaults).
/// </summary>
public static class UiStrings
{
    /// <summary>One localizable string: stable id + one translation per supported language.</summary>
    public sealed record Entry(string Id, string En, string Fr, string Es, string De, string Pt);

    public static readonly Entry[] All =
    {
        new("about.version", "Version", "Version", "Versión", "Version", "Versão"),
        new("about.issue", "Report a problem", "Signaler un problème", "Informar de un problema", "Problem melden", "Relatar um problema"),
        new("about.issue.chooseTitle", "What do you want to report?", "Que voulez-vous signaler ?", "¿Qué quieres informar?", "Was möchten Sie melden?", "O que você quer relatar?"),
        new("about.issue.chooseBody", "Choose Bug for a problem, or Idea for a new feature.", "Choisissez Bug pour un problème, ou Idée pour une nouvelle fonctionnalité.", "Elige Bug para un problema, o Idea para una nueva función.", "Wählen Sie Bug für ein Problem oder Idee für eine neue Funktion.", "Escolha Bug para um problema ou Idea para um novo recurso."),
        new("about.issue.bug", "Bug", "Bug", "Error", "Fehler", "Bug"),
        new("about.issue.idea", "Idea", "Idée", "Idea", "Idee", "Ideia"),
        new("about.rate", "Rate", "Noter", "Valorar", "Bewerten", "Avaliar"),
        new("doc.untitled", "Untitled", "Sans titre", "Sin título", "Unbenannt", "Sem título"),
        new("status.ready", "Ready", "Prêt", "Listo", "Bereit", "Pronto"),
        new("status.chars", "chars", "caractères", "caracteres", "Zeichen", "caracteres"),
        new("status.lnCol", "Ln {0}, Col {1}", "Ligne {0}, Col. {1}", "Lín. {0}, Col. {1}", "Z. {0}, Sp. {1}", "Ln {0}, Col. {1}"),
        new("status.preview", "Preview | ", "Aperçu | ", "Vista previa | ", "Vorschau | ", "Visualização | "),
        new("status.modified", "Modified", "Modifié", "Modificado", "Geändert", "Modificado"),
        new("status.modifiedTip", "This document has unsaved changes", "Ce document contient des modifications non enregistrées", "Este documento tiene cambios sin guardar", "Dieses Dokument hat nicht gespeicherte Änderungen", "Este documento tem alterações não salvas"),
        new("format.title", "Encoding and line endings", "Encodage et fins de ligne", "Codificación y fin de línea", "Kodierung und Zeilenenden", "Codificação e fins de linha"),
        new("format.convert", "Save this document as…", "Enregistrer ce document en…", "Guardar este documento como…", "Dieses Dokument speichern als…", "Salvar este documento como…"),
        new("format.system", "ANSI (system code page)", "ANSI (page de code système)", "ANSI (página de códigos del sistema)", "ANSI (Systemcodepage)", "ANSI (página de código do sistema)"),
        new("format.hint", "Changes are written the next time you save", "Les changements sont écrits au prochain enregistrement", "Los cambios se escriben la próxima vez que guardes", "Änderungen werden beim nächsten Speichern geschrieben", "As alterações são gravadas na próxima vez que você salvar"),
        new("menu.file", "File", "Fichier", "Archivo", "Datei", "Arquivo"),
        new("menu.new", "New", "Nouveau", "Nuevo", "Neu", "Novo"),
        new("tab.new", "New tab", "Nouvel onglet", "Nueva pestaña", "Neuer Tab", "Nova aba"),
        new("menu.closeTab", "Close tab", "Fermer l'onglet", "Cerrar pestaña", "Tab schließen", "Fechar aba"),
        new("tab.untitledNumbered", "Untitled {0}", "Sans titre {0}", "Sin título {0}", "Unbenannt {0}", "Sem título {0}"),
        new("tab.closeNamed", "Close {0}", "Fermer {0}", "Cerrar {0}", "{0} schließen", "Fechar {0}"),
        new("menu.open", "Open...", "Ouvrir...", "Abrir...", "Öffnen...", "Abrir..."),
        new("recent.title", "Recent files", "Fichiers récents", "Archivos recientes", "Zuletzt verwendete Dateien", "Arquivos recentes"),
        new("recent.clear", "Clear list", "Vider la liste", "Vaciar la lista", "Liste leeren", "Limpar lista"),
        new("resume.missing", "The last session could not be reopened", "Impossible de rouvrir la dernière session", "No se pudo reabrir la última sesión", "Die letzte Sitzung konnte nicht wiederhergestellt werden", "Não foi possível reabrir a última sessão"),
        new("resume.missingBody", "Skrib could not reopen {0}. It will open an empty document.", "Skrib n'a pas pu rouvrir {0}. Un document vide sera ouvert.", "Skrib no pudo reabrir {0}. Se abrirá un documento vacío.", "Skrib konnte {0} nicht wieder öffnen. Ein leeres Dokument wird geöffnet.", "O Skrib não pôde reabrir {0}. Um documento vazio será aberto."),
        new("menu.save", "Save", "Enregistrer", "Guardar", "Speichern", "Salvar"),
        new("menu.saveAs", "Save As...", "Enregistrer sous...", "Guardar como...", "Speichern unter...", "Salvar como..."),
        new("menu.restoreBackup", "Restore backup", "Restaurer la sauvegarde", "Restaurar la copia de seguridad", "Sicherung wiederherstellen", "Restaurar backup"),
        new("menu.exit", "Exit", "Quitter", "Salir", "Beenden", "Sair"),
        new("menu.edit", "Edit", "Édition", "Editar", "Bearbeiten", "Editar"),
        new("menu.undo", "Undo", "Annuler", "Deshacer", "Rückgängig", "Desfazer"),
        new("menu.redo", "Redo", "Rétablir", "Rehacer", "Wiederholen", "Refazer"),
        new("menu.cut", "Cut", "Couper", "Cortar", "Ausschneiden", "Recortar"),
        new("menu.copy", "Copy", "Copier", "Copiar", "Kopieren", "Copiar"),
        new("menu.paste", "Paste", "Coller", "Pegar", "Einfügen", "Colar"),
        new("menu.pastePlain", "Paste without formatting", "Coller sans mise en forme", "Pegar sin formato", "Ohne Formatierung einfügen", "Colar sem formatação"),
        new("menu.selectAll", "Select All", "Tout sélectionner", "Seleccionar todo", "Alles auswählen", "Selecionar tudo"),
        new("menu.search", "Find", "Rechercher", "Buscar", "Suchen", "Localizar"),
        new("menu.goToLine", "Go to line...", "Aller à la ligne...", "Ir a la línea...", "Gehe zu Zeile...", "Ir para a linha..."),
        new("menu.timeDate", "Time/date", "Heure et date", "Hora y fecha", "Uhrzeit/Datum", "Hora/data"),
        new("dialog.goToLine.title", "Go to line", "Aller à la ligne", "Ir a la línea", "Gehe zu Zeile", "Ir para a linha"),
        new("dialog.goToLine.body", "Line number (1 - {0}):", "Numéro de ligne (1 - {0}) :", "Número de línea (1 - {0}):", "Zeilennummer (1 - {0}):", "Número da linha (1 - {0}):"),
        new("dialog.goToLine.invalid", "Enter a line number between 1 and {0}.", "Saisissez un numéro de ligne entre 1 et {0}.", "Introduce un número de línea entre 1 y {0}.", "Geben Sie eine Zeilennummer zwischen 1 und {0} ein.", "Digite um número de linha entre 1 e {0}."),
        new("dialog.goToLine.go", "Go", "Aller", "Ir", "OK", "Ir"),
        new("menu.replace", "Replace", "Remplacer", "Reemplazar", "Ersetzen", "Substituir"),
        new("search.findPlaceholder", "Find...", "Trouver...", "Buscar...", "Suchen...", "Localizar..."),
        new("search.replacePlaceholder", "Replace with...", "Remplacer par...", "Reemplazar con...", "Ersetzen durch...", "Substituir por..."),
        new("search.replaceButton", "Replace", "Remplacer", "Reemplazar", "Ersetzen", "Substituir"),
        new("search.replaceAll", "Replace all", "Tout remplacer", "Reemplazar todo", "Alle ersetzen", "Substituir tudo"),
        new("search.matches", "{0} of {1}", "{0} sur {1}", "{0} de {1}", "{0} von {1}", "{0} de {1}"),
        new("search.noMatches", "No matches", "Aucun résultat", "Sin resultados", "Keine Treffer", "Nenhuma correspondência"),
        new("search.next", "Next (Enter)", "Suivant (Entrée)", "Siguiente (Entrar)", "Weiter (Eingabetaste)", "Próximo (Enter)"),
        new("search.previous", "Previous", "Précédent", "Anterior", "Zurück", "Anterior"),
        new("search.close", "Close (Esc)", "Fermer (Échap)", "Cerrar (Esc)", "Schließen (Esc)", "Fechar (Esc)"),
        new("menu.view", "View", "Affichage", "Ver", "Ansicht", "Exibir"),
        new("menu.zoomIn", "Zoom in", "Zoom avant", "Acercar", "Vergrößern", "Aumentar zoom"),
        new("menu.zoomOut", "Zoom out", "Zoom arrière", "Alejar", "Verkleinern", "Diminuir zoom"),
        new("menu.zoomReset", "Default size", "Taille par défaut", "Tamaño predeterminado", "Standardgröße", "Tamanho padrão"),
        new("menu.preview", "Markdown preview", "Aperçu Markdown", "Vista previa de Markdown", "Markdown-Vorschau", "Visualização de Markdown"),
        new("menu.nextTab", "Next tab", "Onglet suivant", "Pestaña siguiente", "Nächster Tab", "Próxima aba"),
        new("menu.prevTab", "Previous tab", "Onglet précédent", "Pestaña anterior", "Vorheriger Tab", "Aba anterior"),
        new("settings.title", "Settings", "Paramètres", "Configuración", "Einstellungen", "Configurações"),
        new("settings.back", "Back", "Retour", "Atrás", "Zurück", "Voltar"),
        new("settings.section.appearance", "Appearance", "Apparence", "Apariencia", "Darstellung", "Aparência"),
        new("settings.theme.title", "App theme", "Thème de l'application", "Tema de la aplicación", "App-Thema", "Tema do aplicativo"),
        new("settings.theme.desc", "Select which app theme to display in Skrib", "Choisissez le thème à afficher dans Skrib", "Elige el tema que se mostrará en Skrib", "Wählen Sie das Thema für Skrib", "Escolha o tema exibido no Skrib"),
        new("settings.theme.light", "Light", "Clair", "Claro", "Hell", "Claro"),
        new("settings.theme.dark", "Dark", "Sombre", "Oscuro", "Dunkel", "Escuro"),
        new("settings.theme.system", "Use system theme", "Utiliser le thème du système", "Usar el tema del sistema", "Systemthema verwenden", "Usar tema do sistema"),
        new("settings.backdrop.title", "Background", "Arrière-plan", "Fondo", "Hintergrund", "Fundo"),
        new("settings.backdrop.desc", "Choose the background shown in Skrib", "Choisissez l'arrière-plan affiché dans Skrib", "Elige el fondo que se mostrará en Skrib", "Wählen Sie den Hintergrund für Skrib", "Escolha o fundo exibido no Skrib"),
        new("settings.backdrop.acrylic", "Acrylic", "Acrylique", "Acrílico", "Acryl", "Acrílico"),
        new("settings.language.title", "Language", "Langue", "Idioma", "Sprache", "Idioma"),
        new("settings.language.desc", "Choose application display language", "Choisissez la langue de l'application", "Elige el idioma de la aplicación", "Wählen Sie die Anzeigesprache der App", "Escolha o idioma de exibição do aplicativo"),
        new("settings.lang.fr", "French (FR)", "Français (FR)", "Français (FR)", "Französisch (FR)", "Francês (FR)"),
        new("settings.lang.es", "Spanish (ES)", "Español (ES)", "Español (ES)", "Spanisch (ES)", "Espanhol (ES)"),
        new("settings.lang.en", "English (EN)", "Anglais (EN)", "Inglés (EN)", "Englisch (EN)", "Inglês (EN)"),
        new("settings.lang.de", "German (DE)", "Allemand (DE)", "Alemán (DE)", "Deutsch (DE)", "Alemão (DE)"),
        new("settings.lang.pt", "Portuguese (BR)", "Portugais (BR)", "Portugués (BR)", "Portugiesisch (BR)", "Português (BR)"),
        new("settings.lang.system", "System", "Système", "Sistema", "System", "Sistema"),
        new("settings.language.change", "Change language", "Changer de langue", "Cambiar idioma", "Sprache ändern", "Alterar idioma"),
        new("settings.section.editor", "Editor", "Éditeur", "Editor", "Editor", "Editor"),
        new("settings.wordWrap.title", "Word wrap", "Retour automatique à la ligne", "Ajuste de línea", "Zeilenumbruch", "Quebra automática de linha"),
        new("settings.wordWrap.desc", "Wrap long lines of text to fit the window width", "Renvoyer automatiquement le texte à la ligne", "Ajusta las líneas largas de texto al ancho de la ventana", "Lange Textzeilen an die Fensterbreite anpassen", "Quebrar linhas longas de texto para caber na largura da janela"),
        new("settings.spellCheck.title", "Spell check", "Vérification orthographique", "Corrección ortográfica", "Rechtschreibprüfung", "Verificação ortográfica"),
        new("settings.spellCheck.desc", "Mark misspelled words while typing", "Signaler les fautes d'orthographe pendant la saisie", "Marca las palabras mal escritas mientras escribes", "Falsch geschriebene Wörter beim Tippen markieren", "Marcar palavras com erros ortográficos ao digitar"),
        new("settings.editorBg.title", "Text area background", "Fond de la zone de texte", "Fondo del área de texto", "Hintergrund des Textbereichs", "Fundo da área de texto"),
        new("settings.editorBg.desc", "Show the app background behind the text", "Afficher l'arrière-plan de l'application derrière le texte", "Mostrar el fondo de la aplicación detrás del texto", "App-Hintergrund hinter dem Text anzeigen", "Mostrar o fundo do aplicativo atrás do texto"),
        new("editor.placeholder", "Start writing…", "Commencez à écrire…", "Empieza a escribir…", "Schreiben Sie los…", "Comece a escrever…"),
        new("settings.section.about", "About this app", "À propos de cette application", "Acerca de esta aplicación", "Über diese App", "Sobre este aplicativo"),
        new("dialog.close", "Close", "Fermer", "Cerrar", "Schließen", "Fechar"),
        new("common.on", "On", "Activé", "Activado", "Ein", "Ativado"),
        new("common.off", "Off", "Désactivé", "Desactivado", "Aus", "Desativado"),
        new("dialog.saveChanges.title", "Save changes?", "Enregistrer les modifications ?", "¿Guardar los cambios?", "Änderungen speichern?", "Salvar alterações?"),
        new("dialog.saveChanges.body", "The document has been modified. Do you want to save it?", "Le document a été modifié. Voulez-vous l'enregistrer ?", "El documento se ha modificado. ¿Quieres guardarlo?", "Das Dokument wurde geändert. Möchten Sie es speichern?", "O documento foi modificado. Deseja salvá-lo?"),
        new("dialog.saveChanges.bodyFile", "The document {0} has been modified. Do you want to save it?", "Le document {0} a été modifié. Voulez-vous l'enregistrer ?", "El documento {0} se ha modificado. ¿Quieres guardarlo?", "Das Dokument {0} wurde geändert. Möchten Sie es speichern?", "O documento {0} foi modificado. Deseja salvá-lo?"),
        new("dialog.dontSave", "Don't save", "Ne pas enregistrer", "No guardar", "Nicht speichern", "Não salvar"),
        new("dialog.cancel", "Cancel", "Annuler", "Cancelar", "Abbrechen", "Cancelar"),
        new("error.readFile", "Unable to read file", "Impossible de lire le fichier", "No se puede leer el archivo", "Datei kann nicht gelesen werden", "Não é possível ler o arquivo"),
        new("error.fileTooLarge", "This file is too large to open ({0} MB max).", "Ce fichier est trop volumineux pour être ouvert ({0} Mo max).", "Este archivo es demasiado grande para abrirse ({0} MB máx.).", "Diese Datei ist zu groß zum Öffnen (max. {0} MB).", "Este arquivo é grande demais para abrir ({0} MB máx.)."),
        new("error.open", "Open error", "Erreur lors de l'ouverture", "Error al abrir", "Fehler beim Öffnen", "Erro ao abrir"),
        new("error.save", "Save error", "Erreur lors de l'enregistrement", "Error al guardar", "Fehler beim Speichern", "Erro ao salvar"),
        new("error.restoreBackup", "Unable to restore the backup", "Impossible de restaurer la sauvegarde", "No se puede restaurar la copia de seguridad", "Sicherung kann nicht wiederhergestellt werden", "Não é possível restaurar o backup"),
        new("error.noBackup", "This document has no backup to restore.", "Ce document n'a pas de sauvegarde à restaurer.", "Este documento no tiene ninguna copia de seguridad que restaurar.", "Dieses Dokument hat keine Sicherung zum Wiederherstellen.", "Este documento não tem backup para restaurar."),
        new("error.backupChanged", "The document changed during the restore; the backup was not applied.", "Le document a changé pendant la restauration ; la sauvegarde n'a pas été appliquée.", "El documento cambió durante la restauración; la copia de seguridad no se aplicó.", "Das Dokument wurde während der Wiederherstellung geändert; die Sicherung wurde nicht angewendet.", "O documento mudou durante a restauração; o backup não foi aplicado."),
        new("dialog.backupNewer.title", "Restore the previous version?", "Restaurer la version précédente ?", "¿Restaurar la versión anterior?", "Vorherige Version wiederherstellen?", "Restaurar a versão anterior?"),
        new("dialog.backupNewer.body", "The backup {0} was saved after this document. Restore it into the editor? Nothing is written until you save.", "La sauvegarde {0} a été enregistrée après ce document. La restaurer dans l'éditeur ? Rien n'est écrit sur le disque avant votre enregistrement.", "La copia de seguridad {0} se guardó después de este documento. ¿Restaurarla en el editor? No se escribe nada en el disco hasta que guarde.", "Die Sicherung {0} wurde nach diesem Dokument gespeichert. In den Editor wiederherstellen? Nichts wird geschrieben, bis Sie speichern.", "O backup {0} foi salvo depois deste documento. Restaurá-lo no editor? Nada é gravado no disco até você salvar."),
        new("dialog.backupNewer.restore", "Restore", "Restaurer", "Restaurar", "Wiederherstellen", "Restaurar"),
        new("dialog.external.title", "The file changed on disk", "Le fichier a été modifié sur le disque", "El archivo ha cambiado en el disco", "Die Datei wurde auf dem Datenträger geändert", "O arquivo mudou no disco"),
        new("dialog.external.body", "{0} was changed by another program.", "{0} a été modifié par un autre programme.", "{0} fue modificado por otro programa.", "{0} wurde von einem anderen Programm geändert.", "{0} foi alterado por outro programa."),
        new("dialog.external.reloadPrompt", "Reload the version on disk?", "Recharger la version du disque ?", "¿Recargar la versión del disco?", "Version auf dem Datenträger neu laden?", "Recarregar a versão no disco?"),
        new("dialog.external.loseChanges", "Your unsaved changes will be lost. Reload anyway?", "Vos modifications non enregistrées seront perdues. Recharger quand même ?", "Tus cambios sin guardar se perderán. ¿Recargar de todos modos?", "Ihre nicht gespeicherten Änderungen gehen verloren. Trotzdem neu laden?", "Suas alterações não salvas serão perdidas. Recarregar mesmo assim?"),
        new("dialog.external.missing", "{0} was deleted or renamed by another program. Save your text to a new file.", "{0} a été supprimé ou renommé par un autre programme. Enregistrez votre texte dans un nouveau fichier.", "{0} se eliminó o se renombró desde otro programa. Guarda tu texto en un archivo nuevo.", "{0} wurde von einem anderen Programm gelöscht oder umbenannt. Speichern Sie Ihren Text in einer neuen Datei.", "{0} foi excluído ou renomeado por outro programa. Salve seu texto em um novo arquivo."),
        new("dialog.external.compare", "Compare…", "Comparer…", "Comparar…", "Vergleichen…", "Comparar…"),
        new("dialog.diff.title", "Compare with the file on disk", "Comparer avec le fichier sur le disque", "Comparar con el archivo en disco", "Mit der Datei auf dem Datenträger vergleichen", "Comparar com o arquivo no disco"),
        new("dialog.diff.summary", "{0} line(s) only in the file, {1} only in your editor.", "{0} ligne(s) seulement dans le fichier, {1} seulement dans votre éditeur.", "{0} línea(s) solo en el archivo, {1} solo en tu editor.", "{0} Zeile(n) nur in der Datei, {1} nur in Ihrem Editor.", "{0} linha(s) apenas no arquivo, {1} apenas no seu editor."),
        new("dialog.diff.legend", "- would be lost by reloading, + would arrive from the file.", "- seraient perdues en rechargeant, + arriveraient du fichier.", "- se perderían al recargar, + llegarían del archivo.", "- würde beim Neuladen verloren gehen, + käme aus der Datei.", "- seriam perdidas ao recarregar, + chegariam do arquivo."),
        new("dialog.diff.empty", "No line differs: only whitespace, line endings or trailing spaces do.", "Aucune ligne ne diffère : seuls les espaces, les fins de ligne ou les espaces de fin diffèrent.", "Ninguna línea difiere: solo los espacios, los finales de línea o los espacios finales.", "Keine Zeile unterscheidet sich: nur Leerzeichen, Zeilenenden oder Leerzeichen am Zeilenende.", "Nenhuma linha difere: apenas espaços, fins de linha ou espaços no final."),
        new("dialog.diff.gap", "… {0} unchanged line(s) …", "… {0} ligne(s) inchangée(s) …", "… {0} línea(s) sin cambios …", "… {0} unveränderte Zeile(n) …", "… {0} linha(s) sem alterações …"),
        new("dialog.diff.truncated", "Only the first {0} of {1} changed blocks are shown; the counts above are complete.", "Seuls les {0} premiers blocs modifiés sur {1} sont affichés ; les comptes ci-dessus sont complets.", "Solo se muestran los primeros {0} de {1} bloques modificados; los recuentos de arriba están completos.", "Nur die ersten {0} von {1} geänderten Blöcken werden angezeigt; die Zählungen oben sind vollständig.", "Apenas os primeiros {0} de {1} blocos alterados são exibidos; as contagens acima estão completas."),
        new("dialog.diff.close", "Close", "Fermer", "Cerrar", "Schließen", "Fechar"),
        new("dialog.external.unreadable", "{0} can't be read right now (it may be locked by another program). Your text is kept here.", "Impossible de lire {0} pour le moment (il est peut-être verrouillé par un autre programme). Votre texte reste ici.", "No se puede leer {0} ahora mismo (puede estar bloqueado por otro programa). Tu texto sigue aquí.", "{0} kann gerade nicht gelesen werden (vielleicht ist sie von einem anderen Programm gesperrt). Ihr Text bleibt hier.", "Não é possível ler {0} agora (pode estar bloqueado por outro programa). Seu texto fica aqui."),
        new("dialog.external.keep", "Keep my version", "Garder ma version", "Conservar mi versión", "Meine Version behalten", "Manter minha versão"),
        new("dialog.external.reload", "Reload", "Recharger", "Recargar", "Neu laden", "Recarregar"),
        new("dialog.draft.title", "Restore your draft?", "Restaurer votre brouillon ?", "¿Restaurar tu borrador?", "Entwurf wiederherstellen?", "Restaurar seu rascunho?"),
        new("dialog.draft.body", "Skrib kept a draft of {0}. Do you want to open it?", "Skrib a conservé un brouillon de {0}. Voulez-vous l'ouvrir ?", "Skrib guardó un borrador de {0}. ¿Quieres abrirlo?", "Skrib hat einen Entwurf von {0} aufbewahrt. Möchten Sie ihn öffnen?", "O Skrib guardou um rascunho de {0}. Deseja abri-lo?"),
        new("dialog.draft.bodyFile", "Skrib kept unsaved changes to {0}. Do you want to restore them?", "Skrib a conservé des modifications non enregistrées de {0}. Voulez-vous les restaurer ?", "Skrib guardó cambios sin guardar de {0}. ¿Quieres restaurarlos?", "Skrib hat nicht gespeicherte Änderungen an {0} aufbewahrt. Möchten Sie sie wiederherstellen?", "O Skrib guardou alterações não salvas de {0}. Deseja restaurá-las?"),
        new("dialog.draft.open", "Restore", "Restaurer", "Restaurar", "Wiederherstellen", "Restaurar"),
        new("dialog.draft.discard", "Discard", "Ignorer", "Descartar", "Verwerfen", "Descartar"),
        new("doc.unsavedDocument", "an unsaved document", "un document non enregistré", "un documento sin guardar", "ein nicht gespeichertes Dokument", "um documento não salvo"),
        new("dialog.backupNewer.keep", "Keep this version", "Garder cette version", "Conservar esta versión", "Diese Version behalten", "Manter esta versão"),
        new("saveAs.txtType", "Text Document", "Document texte (.txt)", "Documento de texto (.txt)", "Textdokument", "Documento de texto"),
        new("saveAs.mdType", "Markdown", "Markdown (.md)", "Markdown (.md)", "Markdown", "Markdown"),
        new("saveAs.otherTextType", "Other text files", "Autres fichiers texte", "Otros archivos de texto", "Andere Textdateien", "Outros arquivos de texto"),
    };

    private static readonly Dictionary<string, Entry> ById = All.ToDictionary(entry => entry.Id);

    /// <summary>
    /// Returns the translation matching the active language ("en"/"fr"/"es"/"de"/"pt"; unknown
    /// languages fall back to French, the language the UI is authored in). An unknown id
    /// returns the id itself: visible in the UI, caught by the coverage tests in CI.
    /// </summary>
    public static string Get(string lang, string id)
    {
        if (!ById.TryGetValue(id, out var entry)) return id;
        return lang switch
        {
            LanguageHelper.English => entry.En,
            LanguageHelper.Spanish => entry.Es,
            LanguageHelper.German => entry.De,
            LanguageHelper.Portuguese => entry.Pt,
            _ => entry.Fr,
        };
    }
}
