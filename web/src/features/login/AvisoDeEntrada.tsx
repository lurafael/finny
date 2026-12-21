import { IconeCanvas } from '../../shared/ui/IconeCanvas';

export type Aviso = 'recusado';

const avisos = {
  recusado: { tom: 'erro', titulo: 'Esta conta Google não tem acesso ao Finny', texto: '' },
} as const;

export function AvisoDeEntrada({ aviso }: { aviso: Aviso }) {
  const { tom, titulo, texto } = avisos[aviso];
  return (
    <div className={`aviso aviso-${tom} aviso-entrada`} role="alert">
      <IconeCanvas nome="aviso" />
      <div><strong>{titulo}</strong> {texto}</div>
    </div>
  );
}
