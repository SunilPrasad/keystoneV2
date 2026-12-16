import { hlm } from './hlm';

describe('hlm class merge (design system)', () => {
  it('keeps a component colour when our text-body size is added', () => {
    expect(hlm('text-sm text-primary-foreground', 'text-body')).toBe(
      'text-primary-foreground text-body',
    );
  });
});
