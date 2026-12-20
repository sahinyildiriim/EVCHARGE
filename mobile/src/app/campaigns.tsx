import * as Clipboard from 'expo-clipboard';
import { router } from 'expo-router';
import { useState } from 'react';
import { ActivityIndicator, Pressable, StyleSheet, View } from 'react-native';

import { Button } from '@/components/button';
import { Card } from '@/components/card';
import { Chip } from '@/components/chip';
import { EmptyState } from '@/components/empty-state';
import { Icon } from '@/components/icon';
import { IconTile } from '@/components/icon-tile';
import { StackScreen } from '@/components/stack-screen';
import { ThemedText } from '@/components/themed-text';
import { formatLongDay } from '@/constants/format';
import { formatMoney } from '@/constants/stations';
import { useResource } from '@/hooks/use-resource';
import { useTheme } from '@/hooks/use-theme';
import { useToast } from '@/hooks/use-toast';
import { errorMessage, get, post } from '@/lib/api/client';
import type { CampaignDto } from '@/lib/api/types';

/** "%15 indirim, en fazla 100 ₺ · DC şarjlarda · yeşil istasyonlarda" */
function conditions(campaign: CampaignDto) {
  return [
    `%${campaign.discountPercent} indirim, en fazla ${formatMoney(campaign.maxDiscountAmount)} ₺`,
    campaign.current && `${campaign.current.toUpperCase()} şarjlarda`,
    campaign.greenStationsOnly && 'yeşil istasyonlarda',
  ]
    .filter(Boolean)
    .join(' · ');
}

export default function CampaignsScreen() {
  const showToast = useToast();
  const resource = useResource('campaigns', () => get<CampaignDto[]>('/api/campaigns'));
  const campaigns = resource.data ?? null;
  const error = campaigns ? null : resource.error;
  const load = resource.reload;
  const [redeeming, setRedeeming] = useState<string | null>(null);

  const redeem = async (campaign: CampaignDto) => {
    setRedeeming(campaign.code);
    try {
      const updated = await post<CampaignDto>('/api/campaigns/redeem', { code: campaign.code });
      resource.mutate((current) => current.map((c) => (c.id === updated.id ? updated : c)));
      showToast(`${campaign.code} hesabınıza eklendi`);
    } catch (e) {
      showToast(errorMessage(e), { tone: 'warning' });
    } finally {
      setRedeeming(null);
    }
  };

  const open = campaigns?.filter((c) => c.status !== 'used').length ?? 0;

  return (
    <StackScreen title="Kampanyalarım" backHref="/profile">
      {!campaigns && !error && <ActivityIndicator style={styles.loading} />}

      {error && (
        <EmptyState icon="local_offer" title="Kampanyalar yüklenemedi" message={error}>
          <Button variant="tonal" label="Tekrar dene" onPress={load} />
        </EmptyState>
      )}

      {campaigns && campaigns.length === 0 && (
        <EmptyState
          icon="local_offer"
          title="Şu an kampanya yok"
          message="Yeni kampanyalar başladığında burada görünür."
        />
      )}

      {campaigns && campaigns.length > 0 && (
        <View style={styles.intro}>
          <ThemedText type="headlineMd">{open} aktif kampanya</ThemedText>
          <ThemedText themeColor="onSurfaceVariant">
            Hesabınıza eklediğiniz kampanya, uygun bir şarjın ödemesinde otomatik uygulanır.
          </ThemedText>
        </View>
      )}

      {campaigns?.map((campaign) => (
        <CampaignCard
          key={campaign.id}
          campaign={campaign}
          busy={redeeming === campaign.code}
          onUse={() => redeem(campaign)}
        />
      ))}
    </StackScreen>
  );
}

type CampaignCardProps = { campaign: CampaignDto; busy: boolean; onUse: () => void };

function CampaignCard({ campaign, busy, onUse }: CampaignCardProps) {
  const theme = useTheme();
  const [copied, setCopied] = useState(false);
  const used = campaign.status === 'used';

  return (
    <Card style={[styles.card, used && styles.used]}>
      <View style={styles.header}>
        <IconTile icon={campaign.greenStationsOnly ? 'eco' : 'local_offer'} size={44} iconSize={20} />
        <View style={styles.grow}>
          <ThemedText type="titleMd" themeColor="onSurface">
            {campaign.title}
          </ThemedText>
          <ThemedText type="bodySm" themeColor="onSurfaceVariant">
            Son gün:{' '}
            {campaign.endsAt ? formatLongDay(Date.parse(campaign.endsAt)) : 'Süresiz'}
          </ThemedText>
        </View>
      </View>
      {campaign.description !== '' && (
        <ThemedText type="bodyMd" themeColor="onSurfaceVariant">
          {campaign.description}
        </ThemedText>
      )}
      <ThemedText type="bodySm" themeColor="onSurfaceVariant">
        {conditions(campaign)}
      </ThemedText>

      <View style={styles.footer}>
        <Pressable
          role="button"
          aria-label={`${campaign.code} kodunu kopyala`}
          onPress={async () => {
            await Clipboard.setStringAsync(campaign.code);
            setCopied(true);
          }}
          style={[styles.code, { borderColor: theme.outlineVariant }]}>
          <ThemedText type="monoMd" themeColor="primary">
            {campaign.code}
          </ThemedText>
          <Icon name={copied ? 'check' : 'content_copy'} size={14} color={theme.primary} />
        </Pressable>
        {campaign.status === 'used' ? (
          <Chip
            icon="check_circle"
            label={
              campaign.discountAmount
                ? `${formatMoney(campaign.discountAmount)} ₺ kazandınız`
                : 'Kullanıldı'
            }
          />
        ) : campaign.status === 'added' ? (
          <Chip tone="accent" icon="check" label="Hesabınızda" />
        ) : (
          <Button
            variant="tonal"
            label={busy ? 'Ekleniyor…' : 'Kullan'}
            disabled={busy}
            onPress={onUse}
            style={styles.use}
          />
        )}
      </View>
      {copied && (
        <ThemedText type="bodySm" themeColor="onSurfaceVariant">
          Kod kopyalandı.{' '}
          <ThemedText
            type="bodySm"
            themeColor="primary"
            onPress={() => router.navigate('/stations')}>
            İstasyon bul
          </ThemedText>
        </ThemedText>
      )}
    </Card>
  );
}

const styles = StyleSheet.create({
  grow: {
    flex: 1,
  },
  intro: {
    gap: 4,
  },
  card: {
    gap: 12,
  },
  used: {
    opacity: 0.6,
  },
  header: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 12,
  },
  footer: {
    flexDirection: 'row',
    alignItems: 'center',
    justifyContent: 'space-between',
    gap: 12,
  },
  code: {
    flexDirection: 'row',
    alignItems: 'center',
    gap: 8,
    paddingHorizontal: 12,
    paddingVertical: 8,
    borderWidth: 1,
    borderStyle: 'dashed',
    borderRadius: 10,
  },
  use: {
    minHeight: 40,
  },
  loading: {
    marginTop: 48,
  },
});
