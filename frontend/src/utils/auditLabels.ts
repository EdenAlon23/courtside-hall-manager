import { t } from '../i18n'

/** Human labels for the server's AuditActions names. Unknown actions fall back to the raw name. */
export const AUDIT_ACTION_LABELS: Record<string, string> = {
  'auth.register': t('הרשמה'),
  'auth.login.succeeded': t('כניסה'),
  'auth.login.failed': t('כניסה נכשלה'),
  'auth.account.locked': t('חשבון ננעל'),
  'auth.password.changed': t('שינוי סיסמה'),
  'user.profile.updated': t('עדכון פרופיל'),
  'user.role.changed': t('שינוי תפקיד'),
  'user.status.changed': t('הפעלה/השבתה של משתמש'),
  'user.player.connected': t('חיבור לכרטיס שחקן'),
  'user.player.disconnected': t('ניתוק מכרטיס שחקן'),
  'privacy.data.exported': t('הורדת המידע שלי'),
  'privacy.account.deleted': t('מחיקת חשבון'),
  'roster.viewed': t('צפייה בסגל'),
  'roster.imported': t('ייבוא סגל מקובץ'),
  'player.added': t('הוספת שחקן'),
  'player.updated': t('עדכון שחקן'),
  'player.removed': t('הסרת שחקן מקבוצה'),
  'player.deleted': t('מחיקת שחקן'),
  'message.sent': t('שליחת הודעה'),
  'audit.viewed': t('צפייה ביומן הביקורת'),
  'retention.purged': t('מחיקה אוטומטית של מידע ישן'),
}

/** Filter groups: each value is a prefix the API matches. */
export const AUDIT_FILTERS: { value: string; label: string }[] = [
  { value: '', label: t('הכול') },
  { value: 'auth', label: t('כניסות וסיסמאות') },
  { value: 'user', label: t('משתמשים') },
  { value: 'roster', label: t('צפייה בסגל') },
  { value: 'player', label: t('שחקנים') },
  { value: 'message', label: t('הודעות') },
  { value: 'privacy', label: t('בקשות פרטיות') },
  { value: 'retention', label: t('מחיקה אוטומטית') },
]
