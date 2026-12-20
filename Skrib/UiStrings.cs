using System.Collections.Generic;
using System.Linq;

namespace Skrib;

/// <summary>
/// All user-facing UI strings in one table, keyed by stable ids, with one translation per
/// supported language. English is the source of truth; French and Spanish follow the same
/// order everywhere, so adding a language only means adding one column per entry.
/// Deliberately free of any WinUI dependency so coverage stays verifiable headlessly
/// (same contract as LanguageHelper / SettingsDefaults).
/// </summary>
public static class UiStrings
{
    /// <summary>One localizable string: stable id + one translation per supported language.</summary>
    public sealed record Entry(string Id, string En, string Fr, string Es);

    public static readonly Entry[] All =
    {
        new("about.version", "Version", "Version", "Versión"),
        new("about.issue", "Report a problem", "Signaler un problème", "Informar de un problema"),
        new("about.issue.chooseTitle", "What do you want to report?", "Que voulez-vous signaler ?", "¿Qué quieres informar?"),
        new("about.issue.chooseBody", "Choose Bug for a problem, or Idea for a new feature.", "Choisissez Bug pour un problème, ou Idée pour une nouvelle fonctionnalité.", "Elige Bug para un problema, o Idea para una nueva función."),
        new("about.issue.bug", "Bug", "Bug", "Error"),
        new("about.issue.idea", "Idea", "Idée", "Idea"),
        new("about.rate", "Rate", "Noter", "Valorar"),
        new("doc.untitled", "Untitled", "Sans titre", "Sin título"),
        new("status.ready", "Ready", "Prêt", "Listo"),
        new("status.chars", "chars", "caractères", "caracteres"),
        new("status.lnCol", "Ln {0}, Col {1}", "Ligne {0}, Col. {1}", "Lín. {0}, Col. {1}"),
        new("status.preview", "Preview | ", "Aperçu | ", "Vista previa | "),
        new("status.modified", "Modified", "Modifié", "Modificado"),
        new("status.modifiedTip", "This document has unsaved changes", "Ce document contient des modifications non enregistrées", "Este documento tiene cambios sin guardar"),
        new("format.title", "Encoding and line endings", "Encodage et fins de ligne", "Codificación y fin de línea"),
        new("format.convert", "Save this document as…", "Enregistrer ce document en…", "Guardar este documento como…"),
        new("format.system", "ANSI (system code page)", "ANSI (page de code système)", "ANSI (página de códigos del sistema)"),
        new("format.hint", "Changes are written the next time you save", "Les changements sont écrits au prochain enregistrement", "Los cambios se escriben la próxima vez que guardes"),
        new("menu.file", "File", "Fichier", "Archivo"),
        new("menu.new", "New", "Nouveau", "Nuevo"),
        new("tab.new", "New tab", "Nouvel onglet", "Nueva pestaña"),
        new("menu.closeTab", "Close tab", "Fermer l'onglet", "Cerrar pestaña"),
        new("tab.untitledNumbered", "Untitled {0}", "Sans titre {0}", "Sin título {0}"),
        new("tab.closeNamed", "Close {0}", "Fermer {0}", "Cerrar {0}"),
        new("menu.open", "Open...", "Ouvrir...", "Abrir..."),
        new("recent.title", "Recent files", "Fichiers récents", "Archivos recientes"),
        new("recent.clear", "Clear list", "Vider la liste", "Vaciar la lista"),
        new("resume.missing", "The last session could not be reopened", "Impossible de rouvrir la dernière session", "No se pudo reabrir la última sesión"),
        new("resume.missingBody", "Skrib could not reopen {0}. It will open an empty document.", "Skrib n'a pas pu rouvrir {0}. Un document vide sera ouvert.", "Skrib no pudo reabrir {0}. Se abrirá un documento vacío."),
        new("menu.save", "Save", "Enregistrer", "Guardar"),
        new("menu.saveAs", "Save As...", "Enregistrer sous...", "Guardar como..."),
        new("menu.restoreBackup", "Restore backup", "Restaurer la sauvegarde", "Restaurar la copia de seguridad"),
        new("menu.exit", "Exit", "Quitter", "Salir"),
        new("menu.edit", "Edit", "Édition", "Editar"),
        new("menu.undo", "Undo", "Annuler", "Deshacer"),
        new("menu.redo", "Redo", "Rétablir", "Rehacer"),
        new("menu.cut", "Cut", "Couper", "Cortar"),
        new("menu.copy", "Copy", "Copier", "Copiar"),
        new("menu.paste", "Paste", "Coller", "Pegar"),
        new("menu.pastePlain", "Paste without formatting", "Coller sans mise en forme", "Pegar sin formato"),
        new("menu.selectAll", "Select All", "Tout sélectionner", "Seleccionar todo"),
        new("menu.search", "Find", "Rechercher", "Buscar"),
        new("menu.goToLine", "Go to line...", "Aller à la ligne...", "Ir a la línea..."),
        new("menu.timeDate", "Time/date", "Heure et date", "Hora y fecha"),
        new("dialog.goToLine.title", "Go to line", "Aller à la ligne", "Ir a la línea"),
        new("dialog.goToLine.body", "Line number (1 - {0}):", "Numéro de ligne (1 - {0}) :", "Número de línea (1 - {0}):"),
        new("dialog.goToLine.invalid", "Enter a line number between 1 and {0}.", "Saisissez un numéro de ligne entre 1 et {0}.", "Introduce un número de línea entre 1 y {0}."),
        new("dialog.goToLine.go", "Go", "Aller", "Ir"),
        new("menu.replace", "Replace", "Remplacer", "Reemplazar"),
        new("search.findPlaceholder", "Find...", "Trouver...", "Buscar..."),
        new("search.replacePlaceholder", "Replace with...", "Remplacer par...", "Reemplazar con..."),
        new("search.replaceButton", "Replace", "Remplacer", "Reemplazar"),
        new("search.replaceAll", "Replace all", "Tout remplacer", "Reemplazar todo"),
        new("search.matches", "{0} of {1}", "{0} sur {1}", "{0} de {1}"),
        new("search.noMatches", "No matches", "Aucun résultat", "Sin resultados"),
        new("search.next", "Next (Enter)", "Suivant (Entrée)", "Siguiente (Entrar)"),
        new("search.previous", "Previous", "Précédent", "Anterior"),
        new("search.close", "Close (Esc)", "Fermer (Échap)", "Cerrar (Esc)"),
        new("menu.view", "View", "Affichage", "Ver"),
        new("menu.zoomIn", "Zoom in", "Zoom avant", "Acercar"),
        new("menu.zoomOut", "Zoom out", "Zoom arrière", "Alejar"),
        new("menu.zoomReset", "Default size", "Taille par défaut", "Tamaño predeterminado"),
        new("menu.preview", "Markdown preview", "Aperçu Markdown", "Vista previa de Markdown"),
        new("menu.nextTab", "Next tab", "Onglet suivant", "Pestaña siguiente"),
        new("menu.prevTab", "Previous tab", "Onglet précédent", "Pestaña anterior"),
        new("settings.title", "Settings", "Paramètres", "Configuración"),
        new("settings.back", "Back", "Retour", "Atrás"),
        new("settings.section.appearance", "Appearance", "Apparence", "Apariencia"),
        new("settings.theme.title", "App theme", "Thème de l'application", "Tema de la aplicación"),
        new("settings.theme.desc", "Select which app theme to display in Skrib", "Choisissez le thème à afficher dans Skrib", "Elige el tema que se mostrará en Skrib"),
        new("settings.theme.light", "Light", "Clair", "Claro"),
        new("settings.theme.dark", "Dark", "Sombre", "Oscuro"),
        new("settings.theme.system", "Use system theme", "Utiliser le thème du système", "Usar el tema del sistema"),
        new("settings.backdrop.title", "Background", "Arrière-plan", "Fondo"),
        new("settings.backdrop.desc", "Choose the background shown in Skrib", "Choisissez l'arrière-plan affiché dans Skrib", "Elige el fondo que se mostrará en Skrib"),
        new("settings.backdrop.acrylic", "Acrylic", "Acrylique", "Acrílico"),
        new("settings.language.title", "Language", "Langue", "Idioma"),
        new("settings.language.desc", "Choose application display language", "Choisissez la langue de l'application", "Elige el idioma de la aplicación"),
        new("settings.lang.fr", "French (FR)", "Français (FR)", "Français (FR)"),
        new("settings.lang.es", "Spanish (ES)", "Español (ES)", "Español (ES)"),
        new("settings.lang.en", "English (EN)", "Anglais (EN)", "Inglés (EN)"),
        new("settings.lang.system", "System", "Système", "Sistema"),
        new("settings.language.change", "Change language", "Changer de langue", "Cambiar idioma"),
        new("settings.section.editor", "Editor", "Éditeur", "Editor"),
        new("settings.wordWrap.title", "Word wrap", "Retour automatique à la ligne", "Ajuste de línea"),
        new("settings.wordWrap.desc", "Wrap long lines of text to fit the window width", "Renvoyer automatiquement le texte à la ligne", "Ajusta las líneas largas de texto al ancho de la ventana"),
        new("settings.spellCheck.title", "Spell check", "Vérification orthographique", "Corrección ortográfica"),
        new("settings.spellCheck.desc", "Mark misspelled words while typing", "Signaler les fautes d'orthographe pendant la saisie", "Marca las palabras mal escritas mientras escribes"),
        new("settings.editorBg.title", "Text area background", "Fond de la zone de texte", "Fondo del área de texto"),
        new("settings.editorBg.desc", "Show the app background behind the text", "Afficher l'arrière-plan de l'application derrière le texte", "Mostrar el fondo de la aplicación detrás del texto"),
        new("editor.placeholder", "Start writing…", "Commencez à écrire…", "Empieza a escribir…"),
        new("settings.section.about", "About this app", "À propos de cette application", "Acerca de esta aplicación"),
        new("dialog.close", "Close", "Fermer", "Cerrar"),
        new("common.on", "On", "Activé", "Activado"),
        new("common.off", "Off", "Désactivé", "Desactivado"),
        new("dialog.saveChanges.title", "Save changes?", "Enregistrer les modifications ?", "¿Guardar los cambios?"),
        new("dialog.saveChanges.body", "The document has been modified. Do you want to save it?", "Le document a été modifié. Voulez-vous l'enregistrer ?", "El documento se ha modificado. ¿Quieres guardarlo?"),
        new("dialog.saveChanges.bodyFile", "The document {0} has been modified. Do you want to save it?", "Le document {0} a été modifié. Voulez-vous l'enregistrer ?", "El documento {0} se ha modificado. ¿Quieres guardarlo?"),
        new("dialog.dontSave", "Don't save", "Ne pas enregistrer", "No guardar"),
        new("dialog.cancel", "Cancel", "Annuler", "Cancelar"),
        new("error.readFile", "Unable to read file", "Impossible de lire le fichier", "No se puede leer el archivo"),
        new("error.fileTooLarge", "This file is too large to open ({0} MB max).", "Ce fichier est trop volumineux pour être ouvert ({0} Mo max).", "Este archivo es demasiado grande para abrirse ({0} MB máx.)."),
        new("error.open", "Open error", "Erreur lors de l'ouverture", "Error al abrir"),
        new("error.save", "Save error", "Erreur lors de l'enregistrement", "Error al guardar"),
        new("error.restoreBackup", "Unable to restore the backup", "Impossible de restaurer la sauvegarde", "No se puede restaurar la copia de seguridad"),
        new("error.noBackup", "This document has no backup to restore.", "Ce document n'a pas de sauvegarde à restaurer.", "Este documento no tiene ninguna copia de seguridad que restaurar."),
        new("error.backupChanged", "The document changed during the restore; the backup was not applied.", "Le document a changé pendant la restauration ; la sauvegarde n'a pas été appliquée.", "El documento cambió durante la restauración; la copia de seguridad no se aplicó."),
        new("dialog.backupNewer.title", "Restore the previous version?", "Restaurer la version précédente ?", "¿Restaurar la versión anterior?"),
        new("dialog.backupNewer.body", "The backup {0} was saved after this document. Restore it into the editor? Nothing is written until you save.", "La sauvegarde {0} a été enregistrée après ce document. La restaurer dans l'éditeur ? Rien n'est écrit sur le disque avant votre enregistrement.", "La copia de seguridad {0} se guardó después de este documento. ¿Restaurarla en el editor? No se escribe nada en el disco hasta que guarde."),
        new("dialog.backupNewer.restore", "Restore", "Restaurer", "Restaurar"),
        new("dialog.external.title", "The file changed on disk", "Le fichier a été modifié sur le disque", "El archivo ha cambiado en el disco"),
        new("dialog.external.body", "{0} was changed by another program.", "{0} a été modifié par un autre programme.", "{0} fue modificado por otro programa."),
        new("dialog.external.reloadPrompt", "Reload the version on disk?", "Recharger la version du disque ?", "¿Recargar la versión del disco?"),
        new("dialog.external.loseChanges", "Your unsaved changes will be lost. Reload anyway?", "Vos modifications non enregistrées seront perdues. Recharger quand même ?", "Tus cambios sin guardar se perderán. ¿Recargar de todos modos?"),
        new("dialog.external.missing", "{0} was deleted or renamed by another program. Save your text to a new file.", "{0} a été supprimé ou renommé par un autre programme. Enregistrez votre texte dans un nouveau fichier.", "{0} se eliminó o se renombró desde otro programa. Guarda tu texto en un archivo nuevo."),
        new("dialog.external.compare", "Compare…", "Comparer…", "Comparar…"),
        new("dialog.diff.title", "Compare with the file on disk", "Comparer avec le fichier sur le disque", "Comparar con el archivo en disco"),
        new("dialog.diff.summary", "{0} line(s) only in the file, {1} only in your editor.", "{0} ligne(s) seulement dans le fichier, {1} seulement dans votre éditeur.", "{0} línea(s) solo en el archivo, {1} solo en tu editor."),
        new("dialog.diff.legend", "- would be lost by reloading, + would arrive from the file.", "- seraient perdues en rechargeant, + arriveraient du fichier.", "- se perderían al recargar, + llegarían del archivo."),
        new("dialog.diff.empty", "No line differs: only whitespace, line endings or trailing spaces do.", "Aucune ligne ne diffère : seuls les espaces, les fins de ligne ou les espaces de fin diffèrent.", "Ninguna línea difiere: solo los espacios, los finales de línea o los espacios finales."),
        new("dialog.diff.gap", "… {0} unchanged line(s) …", "… {0} ligne(s) inchangée(s) …", "… {0} línea(s) sin cambios …"),
        new("dialog.diff.truncated", "Only the first {0} of {1} changed blocks are shown; the counts above are complete.", "Seuls les {0} premiers blocs modifiés sur {1} sont affichés ; les comptes ci-dessus sont complets.", "Solo se muestran los primeros {0} de {1} bloques modificados; los recuentos de arriba están completos."),
        new("dialog.diff.close", "Close", "Fermer", "Cerrar"),
        new("dialog.external.unreadable", "{0} can't be read right now (it may be locked by another program). Your text is kept here.", "Impossible de lire {0} pour le moment (il est peut-être verrouillé par un autre programme). Votre texte reste ici.", "No se puede leer {0} ahora mismo (puede estar bloqueado por otro programa). Tu texto sigue aquí."),
        new("dialog.external.keep", "Keep my version", "Garder ma version", "Conservar mi versión"),
        new("dialog.external.reload", "Reload", "Recharger", "Recargar"),
        new("dialog.draft.title", "Restore your draft?", "Restaurer votre brouillon ?", "¿Restaurar tu borrador?"),
        new("dialog.draft.body", "Skrib kept a draft of {0}. Do you want to open it?", "Skrib a conservé un brouillon de {0}. Voulez-vous l'ouvrir ?", "Skrib guardó un borrador de {0}. ¿Quieres abrirlo?"),
        new("dialog.draft.bodyFile", "Skrib kept unsaved changes to {0}. Do you want to restore them?", "Skrib a conservé des modifications non enregistrées de {0}. Voulez-vous les restaurer ?", "Skrib guardó cambios sin guardar de {0}. ¿Quieres restaurarlos?"),
        new("dialog.draft.open", "Restore", "Restaurer", "Restaurar"),
        new("dialog.draft.discard", "Discard", "Ignorer", "Descartar"),
        new("doc.unsavedDocument", "an unsaved document", "un document non enregistré", "un documento sin guardar"),
        new("dialog.backupNewer.keep", "Keep this version", "Garder cette version", "Conservar esta versión"),
        new("saveAs.txtType", "Text Document", "Document texte (.txt)", "Documento de texto (.txt)"),
        new("saveAs.mdType", "Markdown", "Markdown (.md)", "Markdown (.md)"),
        new("saveAs.otherTextType", "Other text files", "Autres fichiers texte", "Otros archivos de texto"),
    };

    private static readonly Dictionary<string, Entry> ById = All.ToDictionary(entry => entry.Id);

    /// <summary>
    /// Returns the translation matching the active language ("en"/"fr"/"es"; unknown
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
            _ => entry.Fr,
        };
    }
}
