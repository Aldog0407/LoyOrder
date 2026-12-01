import { useEffect, useState } from 'react';
import { guardarCajaReal, guardarConfiguracionReal, obtenerConfiguracionReal, probarCajaReal } from '../services/administracion.js';

const hora = valor => typeof valor === 'string' ? valor.slice(0,5) : '09:00';
export default function ConfiguracionRestauranteReal() {
  const [datos, setDatos] = useState(null);
  const [cargando, setCargando] = useState(true);
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState('');
  const [aviso, setAviso] = useState('');
  const [impresora, setImpresora] = useState({ nombre: 'Caja', direccionIp: '', activa: true });
  useEffect(() => {
    let vivo = true;
    obtenerConfiguracionReal().then(valor => {
      if (!vivo) return;
      setDatos({ ...valor, apertura: hora(valor.apertura), cierre: hora(valor.cierre) });
      if (valor.impresora) setImpresora({ nombre: valor.impresora.nombre, direccionIp: valor.impresora.direccionIp, activa: valor.impresora.activa });
    }).catch(e => { if (vivo) setError(e.message); }).finally(() => { if (vivo) setCargando(false); });
    return () => { vivo = false; };
  }, []);
  const actualizar = (campo, valor) => setDatos(d => ({ ...d, [campo]: valor }));
  async function guardar(event) {
    event.preventDefault(); setGuardando(true); setError('');setAviso('');
    try {
      await guardarConfiguracionReal({ apertura: datos.apertura, cierre: datos.cierre, costoEnvio: Number(datos.costoEnvio),
        permiteDomicilio: datos.permiteDomicilio, permiteRecoleccion: datos.permiteRecoleccion,
        metodosActivos: datos.metodosPago.filter(p => p.activo && p.vinculado).map(p => p.id) });
      setAviso('Configuración real guardada en PostgreSQL.');
    } catch(e) { setError(e.message); } finally { setGuardando(false); }
  }
  async function accionImpresora(tipo) {
    setGuardando(true);setError('');setAviso('');
    try {
      const respuesta = tipo==='guardar' ? await guardarCajaReal(impresora) : await probarCajaReal();
      setAviso(tipo==='guardar'?'Impresora de caja guardada.':`Prueba enviada a impresora: ${JSON.stringify(respuesta)}`);
    } catch(e) { setError(e.message); } finally { setGuardando(false); }
  }
  return <section className="admin-metricas" aria-label="Configuración real del restaurante">
    <div><span className="eyebrow orange">E17 · CONFIGURACIÓN PERSISTENTE</span><h2>Parámetros del restaurante (servidor)</h2><p>Estos valores se guardan en PostgreSQL. Los métodos de pago proceden del catálogo sincronizado con Loyverse.</p></div>
    {cargando && <p role="status">Cargando configuración del servidor…</p>}
    {error && <p role="alert" className="checkout-error">{error}</p>}{aviso && <p role="status" className="settings-hint">{aviso}</p>}
    {datos && <form className="settings-grid" onSubmit={guardar}>
      <section className="surface settings-card"><h3>Horarios y entrega</h3><div className="settings-two">
        <label className="settings-field">Apertura<input type="time" value={datos.apertura} required onChange={e => actualizar('apertura',e.target.value)}/></label>
        <label className="settings-field">Cierre<input type="time" value={datos.cierre} required onChange={e => actualizar('cierre',e.target.value)}/></label></div>
        <label className="settings-field">Tarifa de domicilio (MXN)<input type="number" step="0.01" min="0" max="10000" value={datos.costoEnvio} onChange={e => actualizar('costoEnvio',e.target.value)}/></label>
        <label><input type="checkbox" checked={datos.permiteDomicilio} onChange={e => actualizar('permiteDomicilio',e.target.checked)}/> Habilitar domicilio</label>
        <label><input type="checkbox" checked={datos.permiteRecoleccion} onChange={e => actualizar('permiteRecoleccion',e.target.checked)}/> Habilitar recolección</label>
      </section>
      <section className="surface settings-card"><h3>Métodos de pago de Loyverse</h3>
        {datos.metodosPago.length===0 && <p>No hay métodos sincronizados. Configura Loyverse primero.</p>}
        {datos.metodosPago.map(m => <label key={m.id} className="settings-payment"><span>{m.nombre}<small>{m.vinculado?'Vinculado a Loyverse':'Sin vinculación'}</small></span>
          <input type="checkbox" checked={m.activo && m.vinculado} disabled={!m.vinculado} onChange={e => setDatos(d => ({ ...d, metodosPago: d.metodosPago.map(x=>x.id===m.id?{...x,activo:e.target.checked}:x) }))}/></label>)}
      </section>
      <div className="settings-save"><button type="submit" className="button primary" disabled={guardando || !datos.metodosPago.some(m=>m.activo&&m.vinculado) || ![datos.permiteDomicilio,datos.permiteRecoleccion].some(Boolean)}>{guardando?'Guardando…':'Guardar en servidor'}</button></div>
    </form>}
    <section className="surface settings-card"><h3>Impresora de caja (TCP)</h3><p>Configuración del dispositivo físico. Las pruebas se realizan desde el backend, no desde el navegador.</p>
      <div className="settings-two"><label className="settings-field">Nombre<input value={impresora.nombre} maxLength={100} onChange={e=>setImpresora(v=>({...v,nombre:e.target.value}))}/></label>
        <label className="settings-field">IP de impresora<input value={impresora.direccionIp} placeholder="192.168.1.50" onChange={e=>setImpresora(v=>({...v,direccionIp:e.target.value}))}/></label></div>
      <label><input type="checkbox" checked={impresora.activa} onChange={e=>setImpresora(v=>({...v,activa:e.target.checked}))}/> Habilitada</label>
      <div className="printer-actions"><button type="button" className="button primary" disabled={guardando} onClick={()=>accionImpresora('guardar')}>Guardar impresora</button>
        <button type="button" className="button outline" disabled={guardando||!impresora.activa} onClick={()=>accionImpresora('probar')}>Imprimir ticket de prueba</button></div>
    </section>
  </section>;
}
