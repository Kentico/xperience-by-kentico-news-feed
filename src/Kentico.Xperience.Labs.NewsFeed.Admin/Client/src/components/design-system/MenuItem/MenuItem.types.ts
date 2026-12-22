import type { MouseEventHandler, ReactNode } from "react";

export interface MenuItemProps {
  readonly primaryLabel: string;
  readonly secondaryLabel?: string;
  /** Shown before the primary label, for example a status marker. */
  readonly leading?: ReactNode;
  /** Native tooltip of the whole item. */
  readonly title?: string;
  readonly selected?: boolean;
  readonly disabled?: boolean;
  readonly className?: string;
  readonly onClick?: MouseEventHandler<HTMLButtonElement>;
}
