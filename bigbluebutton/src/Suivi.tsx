import * as React from 'react';
import { useEffect, useRef, useState } from 'react';
import {
  ActionsBarButton, ActionsBarPosition, BbbPluginSdk, PluginApi,
} from 'bigbluebutton-html-plugin-sdk';
import { Alertes } from './alertes';
import { texteSimple } from './commun';

const MAINS = `subscription UjlogMainsLevees {
  user(where: { raiseHand: { _eq: true } }, order_by: [{ raiseHandTime: asc_nulls_last }]) { userId name color }
}`;
const PAROLES = `subscription UjlogParoles {
  user_voice(where: { talking: { _eq: true } }, limit: 12) { userId user { name color } }
}`;
const MESSAGES = `subscription UjlogMessages {
  chat_message_public(where: { messageType: { _eq: "default" } }, order_by: { createdAt: desc }, limit: 8) { messageId message senderId senderName user { color } }
}`;
const BAISSER = `mutation UjlogBaisserMain($userId: String!, $raiseHand: Boolean!) {
  userSetRaiseHand(userId: $userId, raiseHand: $raiseHand)
}`;

const icone = (coupee: boolean) => (
  <svg xmlns="http://www.w3.org/2000/svg" width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2" strokeLinecap="round" strokeLinejoin="round">
    <path d="M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9M10.3 21a1.94 1.94 0 0 0 3.4 0" />
    {coupee && <path d="M3 3l18 18" />}
  </svg>
) as unknown as React.SVGProps<SVGSVGElement>;

interface U { name: string; color?: string }

/** Abonnements : montés seulement pour l'enseignant (modérateur ou présentateur). */
function Enseignant({ api, moi }: { api: PluginApi; moi: string }): null {
  const ref = useRef<Alertes | null>(null);
  if (!ref.current) ref.current = new Alertes();
  const alertes = ref.current;
  const [actives, setActives] = useState(alertes.actives);

  const { data: dMains } = api.useCustomSubscription!<{ user: (U & { userId: string })[] }>(MAINS);
  const { data: dParoles } = api.useCustomSubscription!<{ user_voice: { userId: string; user?: U }[] }>(PAROLES);
  const { data: dMessages } = api.useCustomSubscription!<{ chat_message_public: { messageId: string; message: string; senderId: string | null; senderName: string; user?: U | null }[] }>(MESSAGES);
  // la commande « baisser la main » n'existe que dans les versions récentes du kit
  const [baisser] = api.useCustomMutation ? api.useCustomMutation<{ userId: string; raiseHand: boolean }>(BAISSER) : [null];
  alertes.surBaisser = baisser ? (id) => baisser({ variables: { userId: id, raiseHand: false } }) : null;

  const salle = api.useMeeting ? api.useMeeting()?.data : undefined;
  useEffect(() => { if (salle?.meetingId) alertes.majClasse(salle.meetingId, salle.name); }, [salle?.meetingId, salle?.name]);

  useEffect(() => { alertes.demarrer(); return () => { alertes.arreter(); api.setActionsBarItems([]); }; }, []);

  useEffect(() => {
    if (dMains?.user) alertes.majMains(dMains.user.filter((u) => u.userId !== moi).map((u) => ({ id: u.userId, nom: u.name, couleur: u.color })));
  }, [dMains, moi]);
  useEffect(() => {
    if (dParoles?.user_voice) alertes.majParoles(dParoles.user_voice.filter((v) => v.userId !== moi && v.user?.name).map((v) => ({ id: v.userId, nom: v.user!.name, couleur: v.user!.color })));
  }, [dParoles, moi]);
  useEffect(() => {
    if (dMessages?.chat_message_public) {
      alertes.majMessages(dMessages.chat_message_public.map((m) => ({
        id: m.messageId, nom: m.senderName, couleur: m.user?.color, texte: texteSimple(m.message), moi: m.senderId === moi,
      })).reverse());
    }
  }, [dMessages, moi]);

  useEffect(() => {
    api.setActionsBarItems([new ActionsBarButton({
      icon: { svgContent: icone(!actives) },
      label: actives ? 'Couper les alertes à l\'écran' : 'Activer les alertes à l\'écran',
      tooltip: actives ? 'Alertes à l\'écran activées (cliquer pour couper)' : 'Alertes à l\'écran coupées (cliquer pour activer)',
      position: ActionsBarPosition.RIGHT,
      dataTest: 'ujlogAlertesEcran',
      onClick: () => {
        const oui = alertes.basculer(); setActives(oui);
        if (oui) window.setTimeout(() => alertes.montrer({ genre: 'info', id: 'info', nom: 'Alertes activées', texte: 'Elles s\'afficheront ici quand la classe est réduite.' }, true), 800);
      },
    })]);
  }, [actives]);

  return null;
}

export default function Suivi({ uuid }: { uuid: string }): React.ReactElement | null {
  BbbPluginSdk.initialize(uuid);
  const api = BbbPluginSdk.getPluginApi(uuid);
  const u = api.useCurrentUser!()?.data;
  if (!u?.userId || !(u.role === 'MODERATOR' || u.presenter)) return null;
  return <Enseignant api={api} moi={u.userId} />;
}
