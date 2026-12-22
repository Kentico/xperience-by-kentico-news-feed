import * as React from "react";

/** How long a card stays in view before it counts as seen. */
export const SEEN_AFTER_MS = 1000;

// Steps of 5%, so a card taller than the pane reports as it scrolls through
const THRESHOLDS = Array.from({ length: 21 }, (_, step) => step / 20);

const isNewCard = (card: Element) => card.getAttribute("data-new") === "true";

export interface SeenTarget {
  feedName: string;
  id: string;
}

/**
 * Calls onSeen for a new card once it has been in view for SEEN_AFTER_MS without a break: at least half
 * of the card, or, for a card taller than the pane, at least half of the pane. Not while the tab is hidden.
 *
 * Cards are found under the root by `data-item-id`, with `data-feed-name` and `data-new="true"` while new.
 * Pass a key that changes whenever the rendered cards change, so the observer picks them up.
 */
export const useSeenOnView = (
  rootRef: React.RefObject<HTMLElement | null>,
  cardsKey: string,
  onSeen: (target: SeenTarget) => void,
) => {
  // The latest callback, without restarting the observer
  const onSeenRef = React.useRef(onSeen);
  React.useEffect(() => {
    onSeenRef.current = onSeen;
  }, [onSeen]);

  React.useEffect(() => {
    const root = rootRef.current;
    if (!root || !cardsKey || typeof IntersectionObserver === "undefined") {
      return;
    }

    const timers = new Map<Element, number>();
    const inView = new Set<Element>();

    const stopTimer = (card: Element) => {
      const timer = timers.get(card);
      if (timer !== undefined) {
        window.clearTimeout(timer);
        timers.delete(card);
      }
    };

    const startTimer = (card: Element) => {
      if (
        timers.has(card) ||
        !isNewCard(card) ||
        document.visibilityState !== "visible"
      ) {
        return;
      }

      timers.set(
        card,
        window.setTimeout(() => {
          timers.delete(card);
          const feedName = card.getAttribute("data-feed-name");
          const id = card.getAttribute("data-item-id");
          if (feedName && id && isNewCard(card)) {
            onSeenRef.current({ feedName, id });
          }
        }, SEEN_AFTER_MS),
      );
    };

    const observer = new IntersectionObserver(
      (entries) => {
        entries.forEach((entry) => {
          const paneHeight = entry.rootBounds?.height ?? 0;
          const visible =
            entry.isIntersecting &&
            (entry.intersectionRatio >= 0.5 ||
              (paneHeight > 0 &&
                entry.intersectionRect.height >= paneHeight / 2));

          if (visible) {
            inView.add(entry.target);
            startTimer(entry.target);
          } else {
            inView.delete(entry.target);
            stopTimer(entry.target);
          }
        });
      },
      { root, threshold: THRESHOLDS },
    );

    root.querySelectorAll("[data-item-id]").forEach((card) => {
      observer.observe(card);
    });

    // A hidden tab stops the clock; showing it again restarts it for the cards in view
    const handleVisibility = () => {
      if (document.visibilityState === "visible") {
        inView.forEach(startTimer);
      } else {
        [...timers.keys()].forEach(stopTimer);
      }
    };
    document.addEventListener("visibilitychange", handleVisibility);

    return () => {
      observer.disconnect();
      document.removeEventListener("visibilitychange", handleVisibility);
      [...timers.keys()].forEach(stopTimer);
    };
  }, [rootRef, cardsKey]);
};
