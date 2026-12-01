/** PNG Flaticon assets (decorative; text carries the meaning). */
const ICONS = new Set(['card','cart','cash','delivery','digital','food','logo','menu','pending','printer','repeat','sales','star','store','success']);
export default function UiIcon({ name, className = '' }) {
  const safeName = ICONS.has(name) ? name : 'food';
  return <img className={`ui-icon ui-icon--${safeName} ${className}`} src={`/icons/flaticon/${safeName}.png`} alt="" aria-hidden="true" draggable="false" />;
}
