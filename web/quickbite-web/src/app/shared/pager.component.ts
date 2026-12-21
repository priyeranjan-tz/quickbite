import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

/** Previous / next with "Page x of y"; renders nothing when there is only one page. */
@Component({
  selector: 'app-pager',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (totalPages() > 1) {
      <nav class="pager" aria-label="Pagination">
        <button type="button" class="btn" [disabled]="page() <= 1" (click)="pageChange.emit(page() - 1)">
          Previous
        </button>
        <span>Page {{ page() }} of {{ totalPages() }}</span>
        <button type="button" class="btn" [disabled]="page() >= totalPages()" (click)="pageChange.emit(page() + 1)">
          Next
        </button>
      </nav>
    }
  `,
})
export class PagerComponent {
  readonly page = input.required<number>();
  readonly totalPages = input.required<number>();
  readonly pageChange = output<number>();
}
