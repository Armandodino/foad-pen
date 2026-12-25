import { useEffect, useState } from 'react';
const w = window as any; w.donnees = {}; w.baisses = [];
const use = (k: string) => { const [d, s] = useState<any>(w.donnees[k]); useEffect(() => { const f = () => s(w.donnees[k]); w.addEventListener('maj', f); return () => w.removeEventListener('maj', f); }, []); return { data: d, loading: false }; };
const api = {
  useCurrentUser: () => use('moi'),
  useCustomSubscription: (q: string) => use(/MainsLevees/.test(q) ? 'mains' : /Paroles/.test(q) ? 'paroles' : 'messages'),
  useMeeting: () => ({ data: { meetingId: 'c1', name: 'L3 Géosciences, Hydrologie' } }),
  useCustomMutation: () => [(a: any) => w.baisses.push(a.variables), null],
  setActionsBarItems: (i: any[]) => { const z = document.getElementById('barre')!; z.innerHTML = ''; i.forEach((x) => { const b = document.createElement('button'); b.id = 'suivre'; b.textContent = x.label; b.onclick = x.onClick; z.append(b); }); },
};
export const BbbPluginSdk = { initialize() {}, getPluginApi: () => api };
export class ActionsBarButton { constructor(o: any) { Object.assign(this, o); } }
export const ActionsBarPosition = { RIGHT: 'RIGHT' };
export type PluginApi = any;
