import { useMemo, useRef, useState } from 'react';
import { PanResponder, Pressable, StyleSheet, View } from 'react-native';

import { ThemedText } from '@/components/themed-text';
import { useTheme } from '@/hooks/use-theme';

const THUMB = 28;
const LABEL_WIDTH = 44;

type RangeSliderProps = {
  /** Values the thumbs snap to, shown as labels under the track. */
  labels: readonly string[];
  /** Indexes into `labels`. */
  value: [min: number, max: number];
  onChange: (value: [min: number, max: number]) => void;
  /** Read by screen readers, e.g. "Güç aralığı". */
  label: string;
};

/** Two-thumb slider over a fixed set of steps. Tapping a label moves the nearer thumb there. */
export function RangeSlider({ labels, value, onChange, label }: RangeSliderProps) {
  const theme = useTheme();
  const [width, setWidth] = useState(0);
  const last = labels.length - 1;
  const step = width / last;
  const [min, max] = value;

  const moveNearest = (index: number) => {
    if (index <= min || (index < max && index - min <= max - index)) onChange([index, max]);
    else onChange([min, index]);
  };

  return (
    <View style={styles.container}>
      <View style={styles.trackArea} onLayout={(e) => setWidth(e.nativeEvent.layout.width)}>
        <View style={[styles.track, { backgroundColor: theme.outlineVariant }]} />
        <View
          style={[
            styles.activeTrack,
            { left: min * step, width: (max - min) * step, backgroundColor: theme.primary },
          ]}
        />
        {width > 0 && (
          <>
            <Thumb
              index={min}
              lowest={0}
              highest={max}
              step={step}
              onChange={(next) => onChange([next, max])}
              label={`${label}, en düşük`}
              valueText={labels[min]}
            />
            <Thumb
              index={max}
              lowest={min}
              highest={last}
              step={step}
              onChange={(next) => onChange([min, next])}
              label={`${label}, en yüksek`}
              valueText={labels[max]}
            />
          </>
        )}
      </View>

      <View style={styles.labels}>
        {width > 0 &&
          labels.map((text, index) => (
            <Pressable
              key={text}
              aria-label={`${text} seç`}
              onPress={() => moveNearest(index)}
              hitSlop={8}
              style={[styles.labelHit, { left: index * step - LABEL_WIDTH / 2 }]}>
              <ThemedText
                type="monoMd"
                themeColor={index >= min && index <= max ? 'onSurface' : 'onSurfaceVariant'}
                style={styles.labelText}>
                {text}
              </ThemedText>
            </Pressable>
          ))}
      </View>
    </View>
  );
}

type ThumbProps = {
  index: number;
  lowest: number;
  highest: number;
  step: number;
  onChange: (index: number) => void;
  label: string;
  valueText: string;
};

function Thumb({ index, lowest, highest, step, onChange, label, valueText }: ThumbProps) {
  const theme = useTheme();
  const startIndex = useRef(index);

  // Rebuilt when the props change; the drag keeps working because RN reads the
  // handlers from the current props, and the start index lives in a ref.
  const responder = useMemo(
    () =>
      PanResponder.create({
        onStartShouldSetPanResponder: () => true,
        onMoveShouldSetPanResponder: () => true,
        // Keep the drag when the surrounding ScrollView wants to scroll.
        onPanResponderTerminationRequest: () => false,
        onPanResponderGrant: () => {
          startIndex.current = index;
        },
        onPanResponderMove: (_, { dx }) => {
          const next = Math.min(
            highest,
            Math.max(lowest, Math.round(startIndex.current + dx / step)),
          );
          if (next !== index) onChange(next);
        },
      }),
    [index, lowest, highest, step, onChange],
  );

  return (
    <View
      {...responder.panHandlers}
      role="slider"
      aria-label={label}
      accessibilityValue={{ text: valueText }}
      accessibilityActions={[{ name: 'increment' }, { name: 'decrement' }]}
      onAccessibilityAction={({ nativeEvent }) => {
        const next = index + (nativeEvent.actionName === 'increment' ? 1 : -1);
        if (next >= lowest && next <= highest) onChange(next);
      }}
      hitSlop={12}
      style={[
        styles.thumb,
        {
          left: index * step - THUMB / 2,
          borderColor: theme.primary,
          backgroundColor: theme.surfaceLowest,
        },
      ]}
    />
  );
}

const styles = StyleSheet.create({
  container: {
    paddingHorizontal: THUMB / 2,
    gap: 12,
  },
  trackArea: {
    height: THUMB,
    justifyContent: 'center',
  },
  track: {
    position: 'absolute',
    left: 0,
    right: 0,
    height: 4,
    borderRadius: 2,
  },
  activeTrack: {
    position: 'absolute',
    height: 4,
    borderRadius: 2,
  },
  thumb: {
    position: 'absolute',
    width: THUMB,
    height: THUMB,
    borderWidth: 3,
    borderRadius: THUMB / 2,
    boxShadow: '0 1px 3px rgba(0, 0, 0, 0.15)',
  },
  labels: {
    height: 20,
  },
  labelHit: {
    position: 'absolute',
    width: LABEL_WIDTH,
  },
  labelText: {
    textAlign: 'center',
  },
});
