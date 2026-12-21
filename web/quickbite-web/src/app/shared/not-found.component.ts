import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-not-found',
  imports: [RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <section class="card empty">
      <h1>Page not found</h1>
      <p>There is nothing at this address.</p>
      <a class="btn btn-primary" routerLink="/restaurants">Browse restaurants</a>
    </section>
  `,
})
export class NotFoundComponent {}
