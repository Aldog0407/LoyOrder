import UiIcon from '../components/UiIcon.jsx';
import { useCallback, useEffect, useRef, useState } from 'react';
import { obtenerPedidosOperador, cambiarEstadoPedido, reintentarVenta } from '../services/pedidos.js';
import { money } from '../utils/formato.js';
import Modal from '../components/Modal.jsx';
import EditarPedido from '../components/EditarPedido.jsx';
import { avisoTicket, reimprimirTicket } from '../services/ticket.js';
import { adelantarPedido, avisoComandas, reintentarComandas } from '../services/comandas.js';
import { imprimirTicketNavegador, puedeImprimirTicket } from '../services/ticketNavegador.js';

const ACCIONES_CANCELACION = {
  Recibido: { boton: 'Rechazar pedido', confirmar: 'Confirmar rechazo' },
  'En preparación': { boton: 'Cancelar pedido', confirmar: 'Confirmar cancelación' },
};

export default function OperatorView() {
  const [pedidos, setPedidos] = useState([]);
  const [error, setError] = useState('');
  const [aviso, setAviso] = useState('');
  const [cargando, setCargando] = useState(true);
  const [actualizando, setActualizando] = useState(null);
  const [cierre, setCierre] = useState(null);
  const [editando, setEditando] = useState(null);
  const ocupado = useRef(false);
  const version = useRef(0);
  const activo = useRef(true);
  const cargar = useCallback(async (automatica = false) => {
    if (ocupado.current) return;
    const consulta = ++version.current;
    if (!automatica) setCargando(true);
    try {
      const datos = await obtenerPedidosOperador(automatica);
      if (activo.current && consulta === version.current) { setPedidos(datos); setError(''); }
    } catch (fallo) { if (activo.current && consulta === version.current) setError(fallo.message); }
    finally { if (activo.current && consulta === version.current) setCargando(false); }
  }, []);
  useEffect(() => {
    activo.current = true;
    void cargar();
    const timer = setInterval(() => { if (document.visibilityState === 'visible') void cargar(true); }, 10000);
    return () => { activo.current = false; clearInterval(timer); };
  }, [cargar]);

  async function cambiar(folio, estado, motivo) {
    if (ocupado.current) return;
    ocupado.current = true;
    version.current++;
    setActualizando(folio);
    setError('');
    setAviso('');
    try {
      if (estado === 'REINTENTAR_VENTA') await reintentarVenta(folio);
      else if (estado === 'REIMPRIMIR_TICKET') setAviso(`Ticket de ${folio} reimpreso en ${(await reimprimirTicket(folio)).impresora}.`);
      else if (estado === 'ADELANTAR') setAviso(`${folio} adelantado. ${avisoComandas(await adelantarPedido(folio))}`.trim());
      else if (estado === 'REINTENTAR_COMANDAS') setAviso(avisoComandas(await reintentarComandas(folio)));
      else { const respuesta = await cambiarEstadoPedido(folio, estado, motivo); setAviso(avisoTicket(respuesta) || avisoComandas(respuesta)); }
      setCierre(null);
      ocupado.current = false;
      await cargar();
    } catch (fallo) { setError(fallo.message); }
    finally { ocupado.current = false; setActualizando(null); setCargando(false); }
  }

  const confirmarCierre = cierre && pedidos.some(p => p.folio === cierre.folio && p.estado === cierre.estado)
    ? ACCIONES_CANCELACION[cierre.estado]
    : null;

  return <main className="container page">
    <div className="page-heading"><span className="eyebrow orange">RESTAURANTE</span><h1>Operación de pedidos</h1>
      <p>Pedidos de tu restaurante. Primero aparecen los pendientes de atender.</p>
      <button className="button outline" disabled={cargando || !!actualizando} onClick={() => void cargar()}>Actualizar pedidos</button>
    </div>
    {error && <p className="checkout-error" role="alert">{error}</p>}
    {aviso && <p className="ticket-aviso" role="status">{aviso}</p>}
    {cargando && <p role="status">Consultando pedidos…</p>}
    {!cargando && !error && pedidos.length === 0 && <p>No hay pedidos registrados en tu restaurante.</p>}
    <div className="history-list">{pedidos.map(p => <article className="surface history-card" key={p.folio}>
      <div className="history-main"><h2>{p.folio}</h2><span className={`badge status-badge ${p.estado === 'Entregado' ? 'success' : p.estado === 'Cancelado' ? 'error' : 'warning'}`}><UiIcon name={p.estado === 'Entregado' ? 'success' : 'pending'}/>{p.estado}</span>
        <p>{p.cliente} · {p.tipoEntrega} · {new Date(p.fechaCreacion).toLocaleString('es-MX')}</p>
        <ul>{p.articulos.map((a, i) => <li key={i}>{a.cantidad} × {a.nombreProducto}{a.variante ? ` · ${a.variante}` : ''}</li>)}</ul>
        <strong>{money(p.total)}</strong>
        {p.estado === 'Entregado' && <div role="status"><p>Venta en Loyverse: {p.estadoVenta ?? 'Pendiente'}{p.numeroRecibo ? ` · Recibo ${p.numeroRecibo}` : ''}</p>
          {p.errorVenta && <p className="checkout-error" role="alert">Error de sincronización de Loyverse: {p.errorVenta}</p>}
          {['Fallido', 'Por verificar'].includes(p.estadoVenta) && <button className="button outline" disabled={!!actualizando} onClick={() => void cambiar(p.folio, 'REINTENTAR_VENTA')}>{p.estadoVenta === 'Por verificar' ? 'Consultar recibo otra vez' : 'Reintentar registro de venta'}</button>}</div>}
      </div>
      <div className="history-actions">
        {p.estado === 'Recibido' && <button className="button primary" disabled={!!actualizando} onClick={() => void cambiar(p.folio, 'En preparación')}>Aceptar y preparar</button>}
        {p.estado === 'En preparación' && <button className="button primary" disabled={!!actualizando} onClick={() => void cambiar(p.folio, p.tipoEntrega === 'Domicilio' ? 'Enviado' : 'Listo para recoger')}>{p.tipoEntrega === 'Domicilio' ? 'Marcar Enviado' : 'Listo para recoger'}</button>}
        {['Enviado', 'Listo para recoger'].includes(p.estado) && <button className="button primary" disabled={!!actualizando} onClick={() => void cambiar(p.folio, 'Entregado')}>Marcar entregado</button>}
        {['Enviado', 'Listo para recoger', 'Entregado'].includes(p.estado) && <button className="button outline" disabled={!!actualizando} onClick={() => void cambiar(p.folio, 'REIMPRIMIR_TICKET')}>Reimprimir ticket</button>}
        {p.estado === 'En preparación' && <button className="button outline" disabled={!!actualizando} onClick={() => void cambiar(p.folio, 'ADELANTAR')}>Adelantar pedido</button>}
        {p.estado === 'En preparación' && <button className="button outline" disabled={!!actualizando} onClick={() => void cambiar(p.folio, 'REINTENTAR_COMANDAS')}>Reintentar comandas</button>}
        <button className="button outline" type="button" disabled={!puedeImprimirTicket(p, !!actualizando)} onClick={() => { try { imprimirTicketNavegador(p); } catch (fallo) { setError(fallo.message); } }}>Imprimir en navegador</button>
        {ACCIONES_CANCELACION[p.estado] && <button className="button outline" disabled={!!actualizando} onClick={() => setCierre({ folio: p.folio, estado: p.estado })}>{ACCIONES_CANCELACION[p.estado].boton}</button>}
        <button className="button outline" disabled={!!actualizando} onClick={() => setEditando(p.folio)}>
          {ACCIONES_CANCELACION[p.estado] ? 'Modificar pedido' : 'Ver modificaciones'}
        </button>
        {actualizando === p.folio && <span role="status">Guardando estado…</span>}
      </div>
    </article>)}</div>
    <p className="muted">Se muestran hasta 50 pedidos y se consultan cada 10 segundos con la pestaña visible.</p>
    {editando && <EditarPedido key={editando} folio={editando} onClose={() => setEditando(null)} onCambio={() => void cargar()}/>}
    {confirmarCierre && <Modal label={confirmarCierre.boton} onClose={() => { if (!actualizando) setCierre(null); }}>
      <h2>{confirmarCierre.boton} {cierre.folio}</h2><form onSubmit={event => {
        event.preventDefault();
        const motivo = new FormData(event.currentTarget).get('motivo').trim();
        if (motivo) void cambiar(cierre.folio, 'Cancelado', motivo);
      }}><label>Motivo<textarea name="motivo" required maxLength={1000} disabled={!!actualizando}/></label>
        <button className="button primary full" disabled={!!actualizando}>{confirmarCierre.confirmar}</button>
      </form>{error && <p role="alert">{error}</p>}
    </Modal>}
  </main>;
}
