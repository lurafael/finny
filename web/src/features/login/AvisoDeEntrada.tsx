import { IconeCanvas } from '../../shared/ui/IconeCanvas';

export type Aviso = keyof typeof avisos;

const avisos = {
  cancelado: { tom: 'info', titulo: 'Você não entrou.', texto: 'A janela do Google foi fechada antes do fim.' },
  falha: { tom: 'erro', titulo: 'O Google não respondeu.', texto: 'Confira a internet e tente de novo.' },
  expirado: { tom: 'info', titulo: 'Sua sessão terminou.', texto: 'Suas edições estão salvas. Entre de novo para continuar.' },
  recusado: { tom: 'erro', titulo: 'Esta conta Google não tem acesso ao Finny', texto: '' },
} as const;

export function AvisoDeEntrada({ aviso }: { aviso: Aviso }) {
  const { tom, titulo, texto } = avisos[aviso];
  return (
    <div className={`aviso aviso-${tom} aviso-entrada`} role={tom === 'erro' ? 'alert' : 'status'}>
      <IconeCanvas nome={tom === 'erro' ? 'aviso' : 'info'} />
      <div><strong>{titulo}</strong> {texto}</div>
    </div>
  );
}
