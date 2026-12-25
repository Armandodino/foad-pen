export interface Main { id: string; nom: string; couleur?: string }
export interface Parole { id: string; nom: string; couleur?: string }
export interface Message { id: string; nom: string; couleur?: string; texte: string; moi: boolean }

/** Texte brut d'un message du chat. */
export function texteSimple(s: string): string {
  let t = s || '';
  if (/&(?:lt|gt|amp|quot|#\d+|#x[0-9a-f]+);|<\/?(?:a|b|i|p|br|strong|em|code|pre|ul|ol|li|del)\b/i.test(t)) {
    t = new DOMParser().parseFromString(t.replace(/<br\s*\/?>/gi, ' '), 'text/html').body.textContent || '';
  }
  t = t.replace(/\s+/g, ' ').trim();
  return t.length > 280 ? `${t.slice(0, 277)}...` : t;
}

export const couleur = (c?: string) => (/^#[0-9a-f]{6}$/i.test(c || '') ? c! : '#0F70D7');
export const encoder = (c: [string, string][]) => c.map(([k, v]) => `${k}=${encodeURIComponent(v)}`).join('&');
export function initiales(nom: string): string {
  const m = nom.split(/[\s.-]+/).filter(Boolean);
  return (m.length > 1 ? m[0][0] + m[1][0] : (m[0] || '?').slice(0, 2)).toUpperCase();
}
