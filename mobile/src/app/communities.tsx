import { useState } from 'react';
import { StyleSheet, View } from 'react-native';

import { Button } from '@/components/button';
import { Card } from '@/components/card';
import type { IconName } from '@/components/icon';
import { IconTile } from '@/components/icon-tile';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';

type Community = {
  id: number;
  icon: IconName;
  name: string;
  description: string;
  members: number;
};

// TODO: load communities and memberships from the backend.
const COMMUNITIES: Community[] = [
  {
    id: 1,
    icon: 'electric_car',
    name: 'İstanbul EV Sürücüleri',
    description: 'Şehir içi şarj deneyimleri, yeni istasyonlar ve buluşmalar.',
    members: 2840,
  },
  {
    id: 2,
    icon: 'route',
    name: 'Uzun Yol Planlayıcıları',
    description: 'Şehirlerarası rotalar ve yol üstü hızlı şarj önerileri.',
    members: 1120,
  },
  {
    id: 3,
    icon: 'eco',
    name: 'Yeşil Enerji Gönüllüleri',
    description: 'Yenilenebilir enerjiyle şarj etmeyi teşvik eden topluluk.',
    members: 640,
  },
  {
    id: 4,
    icon: 'forum',
    name: 'Tesla Sahipleri Türkiye',
    description: 'Model bazlı ipuçları, yazılım güncellemeleri ve servis deneyimleri.',
    members: 3910,
  },
];

const formatCount = (n: number) => n.toLocaleString('tr-TR');

export default function CommunitiesScreen() {
  const [joined, setJoined] = useState<number[]>([1]);
  const toggle = (id: number) =>
    setJoined(joined.includes(id) ? joined.filter((j) => j !== id) : [...joined, id]);

  return (
    <StackScreen title="Topluluklarım" backHref="/profile">
      <ThemedText type="bodyMd" themeColor="onSurfaceVariant">
        {joined.length > 0
          ? `${joined.length} topluluğa üyesiniz.`
          : 'Henüz bir topluluğa katılmadınız.'}{' '}
        Diğer sürücülerle deneyim paylaşın.
      </ThemedText>

      {COMMUNITIES.map((community) => {
        const member = joined.includes(community.id);
        return (
          <Card key={community.id} style={styles.card}>
            <View style={styles.header}>
              <IconTile icon={community.icon} size={48} iconSize={22} />
              <View style={styles.grow}>
                <ThemedText type="titleMd" themeColor="onSurface">
                  {community.name}
                </ThemedText>
                <ThemedText type="bodySm" themeColor="onSurfaceVariant">
                  {formatCount(community.members + (member ? 1 : 0))} üye
                </ThemedText>
              </View>
            </View>
            <ThemedText type="bodyMd" themeColor="onSurfaceVariant">
              {community.description}
            </ThemedText>
            <Button
              variant={member ? 'outline' : 'tonal'}
              label={member ? 'Topluluktan ayrıl' : 'Katıl'}
              icon={member ? undefined : 'person_add'}
              onPress={() => toggle(community.id)}
            />
          </Card>
        );
      })}
    </StackScreen>
  );
}

const styles = StyleSheet.create({
  grow: {
    flex: 1,
  },
  card: {
    gap: 12,
  },
  header: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
  },
});
