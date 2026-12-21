import { SymbolView } from 'expo-symbols';
import type { ColorValue } from 'react-native';

/** Material Symbols name (Android and web) → SF Symbols name (iOS). */
const SF_SYMBOLS = {
  add: 'plus',
  add_circle: 'plus.circle',
  arrow_back_ios_new: 'chevron.left',
  arrow_forward: 'arrow.right',
  attach_money: 'turkishlirasign',
  badge: 'person.text.rectangle',
  battery_charging_full: 'battery.100.bolt',
  bolt: 'bolt.fill',
  bookmark: 'bookmark',
  business: 'building.2',
  calendar_month: 'calendar',
  call: 'phone.fill',
  cancel: 'xmark.circle',
  check: 'checkmark',
  check_circle: 'checkmark.circle.fill',
  chevron_right: 'chevron.right',
  close: 'xmark',
  contact_mail: 'person.text.rectangle',
  content_copy: 'doc.on.doc',
  credit_card: 'creditcard',
  dark_mode: 'moon',
  delete: 'trash',
  description: 'doc.plaintext',
  directions: 'arrow.triangle.turn.up.right.diamond',
  directions_car: 'car.fill',
  eco: 'leaf.fill',
  edit: 'pencil',
  electric_car: 'bolt.car',
  electrical_services: 'powerplug.fill',
  emoji_events: 'trophy',
  energy_savings_leaf: 'leaf',
  ev_station: 'ev.charger.fill',
  event_repeat: 'arrow.clockwise',
  expand_more: 'chevron.down',
  favorite: 'heart.fill',
  flag: 'flag.checkered',
  favorite_border: 'heart',
  format_list_bulleted: 'list.bullet',
  forum: 'bubble.left.and.bubble.right',
  groups: 'person.2',
  help: 'questionmark.circle',
  history: 'clock.arrow.circlepath',
  home: 'house',
  info: 'info.circle',
  language: 'globe',
  local_offer: 'tag.fill',
  location_on: 'location',
  lock: 'lock',
  logout: 'rectangle.portrait.and.arrow.right',
  mail: 'envelope',
  map: 'map',
  monitoring: 'chart.xyaxis.line',
  more_vert: 'ellipsis',
  my_location: 'location.fill',
  navigation: 'location.north.line.fill',
  nfc: 'wave.3.right',
  notifications: 'bell',
  payments: 'banknote',
  percent: 'percent',
  person: 'person',
  person_add: 'person.badge.plus',
  phone: 'phone',
  play_circle: 'play.circle.fill',
  power: 'bolt.horizontal.fill',
  qr_code_scanner: 'qrcode.viewfinder',
  receipt_long: 'doc.text',
  roundabout_right: 'arrow.triangle.2.circlepath',
  route: 'point.topleft.down.to.point.bottomright.curvepath',
  schedule: 'clock',
  sell: 'tag',
  send: 'paperplane.fill',
  settings: 'gearshape',
  shield: 'shield',
  sms: 'message',
  speed: 'speedometer',
  star: 'star.fill',
  straight: 'arrow.up',
  support_agent: 'headphones',
  turn_left: 'arrow.turn.up.left',
  turn_right: 'arrow.turn.up.right',
  turn_sharp_left: 'arrow.turn.left.down',
  turn_sharp_right: 'arrow.turn.right.down',
  turn_slight_left: 'arrow.up.left',
  turn_slight_right: 'arrow.up.right',
  u_turn_left: 'arrow.uturn.down',
  swap_vert: 'arrow.up.arrow.down',
  timer: 'timer',
  tune: 'slider.horizontal.3',
  verified_user: 'checkmark.shield',
  visibility: 'eye',
  visibility_off: 'eye.slash',
} as const;

export type IconName = keyof typeof SF_SYMBOLS;

type IconProps = {
  name: IconName;
  size: number;
  color: ColorValue;
};

export function Icon({ name, size, color }: IconProps) {
  return (
    <SymbolView
      name={{ ios: SF_SYMBOLS[name], android: name, web: name }}
      size={size}
      tintColor={color}
    />
  );
}
