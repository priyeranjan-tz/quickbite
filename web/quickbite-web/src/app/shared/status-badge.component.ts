import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { OrderStatus, STATUS_LABELS } from '../orders/order.models';

@Component({
  selector: 'app-status-badge',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="badge" [class]="'status-' + status()">{{ label() }}</span>`,
})
export class StatusBadgeComponent {
  readonly status = input.required<OrderStatus>();

  protected label(): string {
    return STATUS_LABELS[this.status()];
  }
}
